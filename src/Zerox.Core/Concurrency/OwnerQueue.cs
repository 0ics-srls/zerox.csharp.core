using System.Threading.Channels;

namespace Zerox.Core.Concurrency;

// One job at a time, each to its end with its awaits; the caller gets its own job's result.
// The consumer starts when a job arrives and ends when the queue is empty (no thread of its own).
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "The name of the mechanism in assetforge specification §3.7")]
public sealed class OwnerQueue : IDisposable, IAsyncDisposable
{
    private static readonly AsyncLocal<OwnerQueue?> Running = new();

    private readonly Channel<Job> _jobs = Channel.CreateUnbounded<Job>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _lifetime = new();
    private readonly CancellationToken _stopping;   // taken once: the source gives no token after its disposal
    private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _pending;
    private int _consuming;    // 1 while a consumer runs
    private int _disposed;     // 1 from the first disposal on

    public OwnerQueue() => _stopping = _lifetime.Token;

    // Queued plus running jobs.
    public int PendingCount => Volatile.Read(ref _pending);

    private bool IsDisposed => Volatile.Read(ref _disposed) == 1;

    public Task RunAsync(Func<CancellationToken, Task> job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return RunAsync(async token =>
        {
            await job(token).ConfigureAwait(false);
            return true;
        });
    }

    public Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> job)
    {
        ArgumentNullException.ThrowIfNull(job);
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        if (Running.Value == this)
            throw new InvalidOperationException("A job awaited a job of its own queue: it would wait for itself. Start the work with IDetachedWork.Start.");

        var item = new Job<T>(job);
        Interlocked.Increment(ref _pending);
        if (!_jobs.Writer.TryWrite(item))
        {
            Ended();
            throw new ObjectDisposedException(nameof(OwnerQueue));
        }
        StartConsumerWhenIdle();
        return item.Task;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;
        _jobs.Writer.TryComplete();
        _lifetime.Cancel();
        _lifetime.Dispose();       // the token stays canceled for the job in flight and the queued ones
        StartConsumerWhenIdle();   // drains: every queued job is canceled
    }

    // Disposes, then waits for the job in flight to end (its token is canceled): when it returns, no job of this queue
    // runs any more, so what the jobs used may go at once.
    public async ValueTask DisposeAsync()
    {
        if (Running.Value == this)
            throw new InvalidOperationException("A job awaited the disposal of its own queue: it would wait for itself.");

        Dispose();
        if (Volatile.Read(ref _pending) == 0)
            _stopped.TrySetResult();
        await _stopped.Task.ConfigureAwait(false);
    }

    // A job left the queue (run, canceled or refused): the last one after the disposal tells that the queue stopped.
    private void Ended()
    {
        if (Interlocked.Decrement(ref _pending) == 0 && IsDisposed)
            _stopped.TrySetResult();
    }

    // The consumer is an async void work item: it never throws, and if a bug made it throw, the process would stop.
    private void StartConsumerWhenIdle()
    {
        if (Interlocked.CompareExchange(ref _consuming, 1, 0) == 0)
            ThreadPool.QueueUserWorkItem(static async queue => await queue.ConsumeAsync().ConfigureAwait(false), this, preferLocal: false);
    }

    private async Task ConsumeAsync()
    {
        while (true)
        {
            while (_jobs.Reader.TryRead(out var job))
            {
                try
                {
                    if (_stopping.IsCancellationRequested)
                    {
                        job.Cancel();
                        continue;
                    }
                    Running.Value = this;
                    await job.RunAsync(_stopping).ConfigureAwait(false);
                }
                finally
                {
                    Running.Value = null;
                    Ended();
                }
            }
            Volatile.Write(ref _consuming, 0);
            // a job written after the last TryRead and before the flag went to 0: take the consumer back
            if (!_jobs.Reader.TryPeek(out _) || Interlocked.CompareExchange(ref _consuming, 1, 0) != 0)
                return;
        }
    }

    private abstract class Job
    {
        public abstract Task RunAsync(CancellationToken token);

        public abstract void Cancel();
    }

    private sealed class Job<T>(Func<CancellationToken, Task<T>> body) : Job
    {
        private readonly TaskCompletionSource<T> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<T> Task => _completion.Task;

        // The job's outcome, success or exception, goes to its caller: nothing is hidden, it changes hands.
        public override async Task RunAsync(CancellationToken token)
        {
            try
            {
                _completion.SetResult(await body(token).ConfigureAwait(false));
            }
            catch (OperationCanceledException exception) when (exception.CancellationToken == token)
            {
                _completion.SetCanceled(token);
            }
            catch (Exception exception)   // handed to the one caller waiting for it
            {
                _completion.SetException(exception);
            }
        }

        public override void Cancel() => _completion.TrySetCanceled();
    }
}
