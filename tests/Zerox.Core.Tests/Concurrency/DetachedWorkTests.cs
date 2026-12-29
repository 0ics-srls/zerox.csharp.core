using System.Collections.Concurrent;
using Zerox.Core.Concurrency;

namespace Zerox.Core.Tests.Concurrency;

public class DetachedWorkTests
{
    private const string Words = "The sample work";
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Should_HandTheFailureWithItsWords_WhenTheWorkThrowsAfterAnAwait()
    {
        var failures = new RecordedFailures();
        var failure = new InvalidOperationException("boom");

        new DetachedWork(failures).Start(async () =>
        {
            await Task.Yield();
            throw failure;
        }, Words);

        var (handed, what) = await failures.NextAsync(Ct).AsTask().WaitAsync(Limit, Ct);
        handed.Should().BeSameAs(failure);
        what.Should().Be(Words);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Should_HandTheFailureWithItsWords_WhenTheWorkThrowsBeforeItsFirstAwait(bool throwsBeforeReturningItsTask)
    {
        var failures = new RecordedFailures();
        var failure = new InvalidOperationException("boom");
        // an async work throws before its first await: its task is faulted at once; the other delegate throws
        // before it returns any task
        Func<Task> work = throwsBeforeReturningItsTask
            ? () => throw failure
            : async () => throw failure;

        new DetachedWork(failures).Start(work, Words);

        var (handed, what) = await failures.NextAsync(Ct).AsTask().WaitAsync(Limit, Ct);
        handed.Should().BeSameAs(failure);
        what.Should().Be(Words);
    }

    [Fact]
    public async Task Should_HandNothing_WhenTheWorkEndsWell()
    {
        var failures = new RecordedFailures();
        var detached = new DetachedWork(failures);
        var started = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);

        detached.Start(() => Started(started, EndsWellAsync()), Words);
        var running = await started.Task.WaitAsync(Limit, Ct);
        await running.WaitAsync(Limit, Ct);

        failures.IsEmpty.Should().BeTrue();
        await HandedNothingAfterItsEndAsync(detached, failures);
    }

    [Fact]
    public async Task Should_HandNothing_WhenTheWorkEndsByACancellation()
    {
        var failures = new RecordedFailures();
        var detached = new DetachedWork(failures);
        var started = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();

        detached.Start(() => Started(started, EndsByCancellationAsync(cancellation.Token)), Words);
        var running = await started.Task.WaitAsync(Limit, Ct);
        await cancellation.CancelAsync();
        await Task.WhenAny(running).WaitAsync(Limit, Ct);

        failures.IsEmpty.Should().BeTrue();
        await HandedNothingAfterItsEndAsync(detached, failures);
    }

    [Fact]
    public async Task Should_RunTheNextWork_WhenTheOneBeforeFailed()
    {
        var failures = new RecordedFailures();
        var detached = new DetachedWork(failures);
        var ran = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        detached.Start(() => throw new InvalidOperationException("boom"), "The failing work");
        await failures.NextAsync(Ct).AsTask().WaitAsync(Limit, Ct);

        detached.Start(() =>
        {
            ran.SetResult();
            return Task.CompletedTask;
        }, "The next work");

        await ran.Task.WaitAsync(Limit, Ct);
    }

    [Fact]
    public async Task Should_AcceptAJobOfTheCallersQueue_WhenStartedFromAJobOfThatQueue()
    {
        using var queue = new OwnerQueue();
        var detached = new DetachedWork(new RecordedFailures());
        var steps = new ConcurrentQueue<string>();
        var inner = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await queue.RunAsync(_ =>
        {
            detached.Start(async () =>
            {
                await queue.RunAsync(_ =>
                {
                    steps.Enqueue("inner");
                    return Task.CompletedTask;
                });
                inner.SetResult();
            }, "The work that queues a job of the queue it was started from");
            steps.Enqueue("outer");
            return Task.CompletedTask;
        }).WaitAsync(Limit, Ct);
        await inner.Task.WaitAsync(Limit, Ct);

        steps.Should().Equal("outer", "inner");
    }

    // Accepted, it would stop the process at the first work that fails.
    [Fact]
    public void Should_Throw_WhenTheFailuresHandlerIsNull()
    {
        var create = () => new DetachedWork(null!);

        create.Should().Throw<ArgumentNullException>().WithParameterName("failures");
    }

    public static TheoryData<Action<IDetachedWork>, Type> RefusedWorks()
    {
        var data = new TheoryData<Action<IDetachedWork>, Type>();
        data.Add(detached => detached.Start(null!, Words), typeof(ArgumentNullException));
        data.Add(detached => detached.Start(() => Task.CompletedTask, ""), typeof(ArgumentException));
        data.Add(detached => detached.Start(() => Task.CompletedTask, "   "), typeof(ArgumentException));
        return data;
    }

    [Theory]
    [MemberData(nameof(RefusedWorks))]
    public void Should_Throw_WhenTheWorkIsNullOrItsWordsAreBlank(Action<IDetachedWork> start, Type expected)
    {
        var detached = new DetachedWork(new RecordedFailures());

        Action act = () => start(detached);

        act.Should().Throw<ArgumentException>().Which.Should().BeOfType(expected);
    }

    // The proof that a work's end handed nothing: the first failure the handler receives is that of a failing
    // work started after that end.
    private static async Task HandedNothingAfterItsEndAsync(DetachedWork detached, RecordedFailures failures)
    {
        detached.Start(() => throw new InvalidOperationException("boom"), "The failing work");
        var (_, what) = await failures.NextAsync(Ct).AsTask().WaitAsync(Limit, Ct);
        what.Should().Be("The failing work");
    }

    // Hands the work's own task to the test as the work starts: a test awaits the work's end through it.
    private static Task Started(TaskCompletionSource<Task> started, Task running)
    {
        started.SetResult(running);
        return running;
    }

    private static async Task EndsWellAsync() => await Task.Yield();

    private static async Task EndsByCancellationAsync(CancellationToken token) => await Task.Delay(Timeout.InfiniteTimeSpan, token);
}
