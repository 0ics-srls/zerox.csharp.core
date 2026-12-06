using System.Threading.Channels;
using Microsoft.Extensions.Time.Testing;
using Zerox.Core.Concurrency;
using Zerox.Core.Scheduling;
using Zerox.Core.Tests.Concurrency;

namespace Zerox.Core.Tests.Scheduling;

public sealed class WorkingProcessTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly FakeTimeProvider _clock = new();
    private readonly RecordedFailures _failures = new();
    private readonly Channel<long> _cycles = Channel.CreateUnbounded<long>();
    private long _count;

    // Each cycle writes its number; the test reads them in order, each within the limit.
    private WorkingProcess Counting(TimeSpan period, Func<CancellationToken, Task>? body = null)
        => new(new DetachedWork(_failures), _failures, "Counting", async ct =>
        {
            if (body is not null)
                await body(ct);
            _cycles.Writer.TryWrite(Interlocked.Increment(ref _count));
        }, period, _clock);

    private Task<long> NextCycleAsync() => _cycles.Reader.ReadAsync(Token).AsTask().WaitAsync(Limit, Token);

    [Fact]
    public async Task Should_RunTheFirstCycleAtOnce_WhenStarted()
    {
        await using var process = Counting(TimeSpan.FromMilliseconds(100));

        process.Start();

        (await NextCycleAsync()).Should().Be(1);
        process.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Should_RunACyclePerPeriod_WhenTheClockAdvances()
    {
        await using var process = Counting(TimeSpan.FromMilliseconds(100));
        process.Start();
        (await NextCycleAsync()).Should().Be(1);

        _clock.Advance(TimeSpan.FromMilliseconds(100));
        (await NextCycleAsync()).Should().Be(2);
        _clock.Advance(TimeSpan.FromMilliseconds(100));
        (await NextCycleAsync()).Should().Be(3);

        await process.StopAsync();
        process.CyclesDone.Should().Be(3);
    }

    [Fact]
    public async Task Should_StopCycling_WhenStopped()
    {
        await using var process = Counting(TimeSpan.FromMilliseconds(100));
        process.Start();
        (await NextCycleAsync()).Should().Be(1);

        await process.StopAsync();
        process.IsActive.Should().BeFalse();
        _clock.Advance(TimeSpan.FromSeconds(1));
        _cycles.Reader.TryRead(out _).Should().BeFalse();

        process.Start();
        (await NextCycleAsync()).Should().Be(2);
        process.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Should_EndTheLoop_WhenTheStopCancelsTheCycleInFlight()
    {
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var process = Counting(TimeSpan.FromMilliseconds(100), async ct =>
        {
            running.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);   // honours the token: throws when the stop cancels it
        });
        process.Start();
        await running.Task.WaitAsync(Limit, Token);

        await process.StopAsync();   // before the fix the cancellation escaped the loop and took the test host down

        process.IsActive.Should().BeFalse();
        process.CyclesDone.Should().Be(0);
        _cycles.Reader.TryRead(out _).Should().BeFalse();
    }

    [Fact]
    public async Task Should_EndWithoutAFailure_WhenStoppedWhileACycleRuns()
    {
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var process = Counting(TimeSpan.FromMilliseconds(100), async ct =>
        {
            running.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);   // honours the token: throws when the stop cancels it
        });
        process.Start();
        await running.Task.WaitAsync(Limit, Token);

        await process.StopAsync();

        process.IsActive.Should().BeFalse();
        _failures.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public async Task Should_HandTheFailureWithTheProcessName_WhenACycleThrows()
    {
        var failure = new InvalidOperationException("the cycle failed");
        await using var process = Counting(TimeSpan.FromMilliseconds(100), _ => throw failure);
        process.Start();

        var (handed, what) = await _failures.NextAsync(Token).AsTask().WaitAsync(Limit, Token);

        handed.Should().BeSameAs(failure);
        what.Should().Be("Counting");
    }

    [Fact]
    public async Task Should_RunTheNextCycleAtTheNextTick_WhenACycleThrows()
    {
        var attempts = 0;
        await using var process = Counting(TimeSpan.FromMilliseconds(100), _ =>
            ++attempts == 1 ? throw new InvalidOperationException("the cycle failed") : Task.CompletedTask);
        process.Start();
        await _failures.NextAsync(Token).AsTask().WaitAsync(Limit, Token);

        _clock.Advance(TimeSpan.FromMilliseconds(100));
        (await NextCycleAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Should_NotCountTheCycle_WhenACycleThrows()
    {
        var period = TimeSpan.FromMilliseconds(100);
        var measured = TimeSpan.FromMilliseconds(30);
        var attempts = 0;
        await using var process = Counting(period, _ =>
        {
            if (++attempts == 2)
                throw new InvalidOperationException("the cycle failed");
            _clock.Advance(measured);
            return Task.CompletedTask;
        });
        process.Start();
        (await NextCycleAsync()).Should().Be(1);
        process.LastCycle.Should().Be(measured);

        _clock.Advance(period - measured);   // the next tick: this cycle throws
        await _failures.NextAsync(Token).AsTask().WaitAsync(Limit, Token);
        await process.StopAsync();

        process.CyclesDone.Should().Be(1);
        process.LastCycle.Should().Be(measured);
        process.MeanCycle.Should().Be(measured);
    }

    [Fact]
    public async Task Should_MeasureTheCycles_WhenTheyRun()
    {
        await using var process = Counting(TimeSpan.FromSeconds(1), Work.Of(() => _clock.Advance(TimeSpan.FromMilliseconds(30))));
        process.Start();
        (await NextCycleAsync()).Should().Be(1);

        _clock.Advance(TimeSpan.FromMilliseconds(970));
        (await NextCycleAsync()).Should().Be(2);
        await process.StopAsync();

        process.CyclesDone.Should().Be(2);
        process.LastCycle.Should().Be(TimeSpan.FromMilliseconds(30));
        process.MeanCycle.Should().Be(TimeSpan.FromMilliseconds(30));
    }

    [Fact]
    public async Task Should_RunTheScheduler_WhenItIsTheCycle()
    {
        var scheduler = new JobScheduler("Scheduler", _clock);
        int a = 0, b = 0, p = 0;
        scheduler.CreateMainJob("A", Work.Of(() => a++));
        scheduler.CreateMainJob("B", Work.Of(() => b++));
        scheduler.CreatePriorityJob("P", Work.Of(() => p++));
        await using var process = Counting(TimeSpan.FromMilliseconds(10), scheduler.TickAsync);
        process.Start();
        (await NextCycleAsync()).Should().Be(1);

        for (var cycle = 2; cycle <= 6; cycle++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(10));
            (await NextCycleAsync()).Should().Be(cycle);
        }
        await process.StopAsync();

        // main ring: SlowQueue, A, B
        a.Should().Be(2);
        b.Should().Be(2);
        p.Should().Be(6);
    }

    [Fact]
    public async Task Should_ThrowInvalidOperation_WhenStartedTwice()
    {
        await using var process = Counting(TimeSpan.FromMilliseconds(100));
        process.Start();

        FluentActions.Invoking(process.Start).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Should_RejectThePeriod_WhenItIsNotPositive()
    {
        FluentActions.Invoking(() => new WorkingProcess(new DetachedWork(_failures), _failures, "Zero", _ => Task.CompletedTask, TimeSpan.Zero, _clock))
            .Should().Throw<ArgumentOutOfRangeException>();
    }
}
