using System.Threading.Channels;
using Zerox.Core.Concurrency;

namespace Zerox.Core.Tests.Concurrency;

// Records, in order, the failures a detached work hands over; a test awaits the next one.
public class RecordedFailures : IDetachedFailures
{
    private readonly Channel<(Exception Failure, string What)> _failed = Channel.CreateUnbounded<(Exception, string)>();

    public bool IsEmpty => !_failed.Reader.TryPeek(out _);

    public void Failed(Exception failure, string what) => _failed.Writer.TryWrite((failure, what));

    public ValueTask<(Exception Failure, string What)> NextAsync(CancellationToken ct) => _failed.Reader.ReadAsync(ct);
}
