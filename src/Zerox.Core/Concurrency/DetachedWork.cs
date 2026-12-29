namespace Zerox.Core.Concurrency;

/// <summary>Starts work nobody awaits, outside the caller's flow.</summary>
public interface IDetachedWork
{
    /// <summary>Starts the work; an exception escaping it is handed to the failures with these words, and the
    /// process goes on. A cancellation escaping it is its end.</summary>
    void Start(Func<Task> work, string what);
}

/// <summary>Receives the exception that escaped a detached work.</summary>
public interface IDetachedFailures
{
    void Failed(Exception failure, string what);
}

public class DetachedWork(IDetachedFailures failures) : IDetachedWork
{
    private readonly IDetachedFailures _failures = failures ?? throw new ArgumentNullException(nameof(failures));

    public void Start(Func<Task> work, string what)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentException.ThrowIfNullOrWhiteSpace(what);
        using (ExecutionContext.SuppressFlow())
            ThreadPool.QueueUserWorkItem(static async item => await item.Self.RunAsync(item.Work, item.What).ConfigureAwait(false),
                (Self: this, Work: work, What: what), preferLocal: false);
    }

    private async Task RunAsync(Func<Task> work, string what)
    {
        try
        {
            await work().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // the work's end, asked by whoever cancelled it
        }
        catch (Exception failure)   // the one place a detached work's failure changes hands: to its handler
        {
            _failures.Failed(failure, what);
        }
    }
}
