# TDDAB Plan: Detached work hands its failure to a handler
**Date:** 2026-12-06

<mission>
zerox.csharp.core is the reusable C# core of 0ics (.NET 10, C# 14, solution `zerox.csharp.core.slnx`; `src/Zerox.Core`
has no UI and no DI container: constructor injection only). assetforge consumes it as a submodule.

The defect this plan removes, as the code stands before its first block: `OwnerQueue.StartDetached(Func<Task> work)` (`src/Zerox.Core/Concurrency/OwnerQueue.cs`) starts work outside the
caller's flow as an async-void pool item: an exception escaping the work STOPS THE PROCESS. `WorkingProcess`
(`src/Zerox.Core/Scheduling/WorkingProcess.cs`) and `RemoteDataProvider` (`src/Zerox.Core/Statistics/RemoteDataProvider.cs`)
start their loops with it, so a cycle that throws stops the process too. The owner's rule (2026-12-06): an unexpected
exception is never swallowed and never ends the application — it reaches the handler of its piece, which records it and
tells it, and the application goes on. This plan makes detached work a service that hands every escaping failure to a
handler given at construction, moves the two loops onto it, and removes the static start (one mechanism).

Decided (do not reopen):
1. `IDetachedWork` (`Zerox.Core.Concurrency`): `void Start(Func<Task> work, string what)` — starts the work outside the
   caller's flow (nothing of the caller's `AsyncLocal` state is inherited, as today); `what` names the work in words for
   whoever reads the failure. `IDetachedFailures`: `void Failed(Exception failure, string what)`.
   `DetachedWork(IDetachedFailures failures) : IDetachedWork` is the one implementation: public, not sealed.
2. An exception escaping the work — thrown before its first await or after — is handed to `IDetachedFailures.Failed`
   with the work's `what`, once; the process goes on. An `OperationCanceledException` escaping the work is the work's
   end, not a failure: it is not handed over. Nothing else is caught anywhere.
3. `WorkingProcess` and `RemoteDataProvider` receive an `IDetachedWork` by constructor (their first parameter) and start
   their loop with it. Inside the loop a cycle (a collect) that throws is handed to the SAME handler through the
   detached work's failures — so `DetachedWork` exposes nothing more: the loop catches the cycle's exception itself,
   reports it through an `IDetachedFailures` it also receives by constructor (second parameter), and runs the next
   cycle at the next tick; a failed cycle is not counted in `CyclesDone`, `LastCycle`, `MeanCycle`. The cancellation the
   stop asked for still ends the loop.
4. `OwnerQueue.StartDetached` is removed; the message of `OwnerQueue.RunAsync` ("A job awaited a job of its own queue…")
   names `IDetachedWork.Start` instead. `OwnerQueue` is otherwise untouched.
5. `CLAUDE.md` rule "No exception is hidden…" gains: "work started detached hands an escaping exception to
   `IDetachedFailures` (the process goes on)"; `docs/catalog.md` rows 13–14 say the new shape; `CHANGELOG.md` gets a
   Breaking entry (the removed static, the two constructors).

## Shared Capabilities
| Capability (what it does) | Owner (path + symbol) | Consumed by |
|---|---|---|
| Start work outside the caller's flow, an escaping failure handed to a handler | `src/Zerox.Core/Concurrency/DetachedWork.cs`: `IDetachedWork`, `IDetachedFailures`, `DetachedWork` — NEW (block 01) | blocks 02, 03 |
| A recording double of the failures for the tests | `tests/Zerox.Core.Tests/Concurrency/RecordedFailures.cs`: `RecordedFailures : IDetachedFailures` (a channel of `(Exception, string)` the test awaits) — NEW (block 01) | blocks 02, 03 |

## Design principles
- KISS (code-principles.md 1.1): one interface with one method to start, one to receive a failure; no options.
- DRY (code-principles.md 1.2, principles.md 2.1): one way to start detached work — the static start leaves in block 03.
- SRP (1.4): `DetachedWork` starts and hands over; what a failure means is its handler's.
- OCP (1.5): another handler is another `IDetachedFailures`; `DetachedWork` is not edited.
- LSP (1.6), ISP (1.7): two one-method interfaces; nobody implements a no-op.
- DIP (1.8): the loops depend on `IDetachedWork` and `IDetachedFailures`, given by constructor.
- A class stays open to inheritance (1.9): the new public classes are not `sealed`.

## Code rules
- A RED test fails: it does not compile, because what it uses does not exist yet, or it runs and fails. Run it and read the result — do not work it out. A test that passes is not a RED: change its data (a date, an id, an input), never its assertions, run it again, and name it in the answer. Nothing is written to make a RED compile: no stand-in type, no local interface, no cast, no edit of generated code — testing-principles.md 1.1, 2.1
- The plan ends with 0 errors and 0 warnings. Nothing is pre-existing: what is problematic is declared in this mission; any other failure met during the execution — a test, a warning, the environment — is fixed in FIX with Protocol D — principles.md 6.1
- Everything in the repository is English; test names `Should_<Outcome>_When<Condition>` — zerox `CLAUDE.md`
- Library code awaits with `ConfigureAwait(false)` (CA2007); everything async, no blocking wait — zerox `CLAUDE.md`
- A test waits for the signal the code gives (the recorded failure's channel, a cycle's channel) with a deadline, never sleeps or polls; time is the `FakeTimeProvider` the tests already use — testing-principles.md 4.4, 4.5
- A test has one action and its name states the behaviour — testing-principles.md 1.3, 1.4
- Nothing suppressed: no pragma, no new `SuppressMessage`, no `!` — principles.md 6.1, code-principles.md 3.3
- `docs/catalog.md` changes in the same block that changes the public surface — zerox `CLAUDE.md`
- Use the mcp__lsai__* tools for every lookup of C# symbols.
- The file `.ai-agent` shows as modified in `git status`: it is not this plan's, never add it. No push.

## Commands
Every command runs from the repository root (this repository: `externals/zerox.csharp.core` of assetforge); one that needs another folder runs in a subshell — `(cd web && npm test)` — so the next one still starts from the root.
- Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && dotnet format zerox.csharp.core.slnx --verify-no-changes && ast-grep scan`
- Regression: `dotnet test --solution zerox.csharp.core.slnx --stop-on-fail on --filter-not-trait "Category=Integration"`
- No criterion needs a running service.
</mission>

<block id="01-detached-work">
## TDDAB-1: Start detached work whose failure reaches a handler

<intro>
Delivers the capability "start work outside the caller's flow, an escaping failure handed to a handler" (decisions 1, 2):
`src/Zerox.Core/Concurrency/DetachedWork.cs` (new: the two interfaces and the class), the double
`tests/Zerox.Core.Tests/Concurrency/RecordedFailures.cs`, tests `tests/Zerox.Core.Tests/Concurrency/DetachedWorkTests.cs`.
Nothing existing changes in this block (`OwnerQueue.StartDetached` stays until block 03).
Focused run: `dotnet test --project tests/Zerox.Core.Tests --filter-method "*DetachedWork*"`
</intro>

<red>
- test: Should_HandTheFailureWithItsWords_WhenTheWorkThrowsAfterAnAwait — fails now: `DetachedWork` does not exist
- test: Should_HandTheFailureWithItsWords_WhenTheWorkThrowsBeforeItsFirstAwait — fails now: `DetachedWork` does not exist
- test: Should_HandNothing_WhenTheWorkEndsWell — the work's own signal is awaited, then the recorded failures are empty — fails now: `DetachedWork` does not exist
- test: Should_HandNothing_WhenTheWorkEndsByACancellation — fails now: `DetachedWork` does not exist
- test: Should_RunTheNextWork_WhenTheOneBeforeFailed — fails now: `DetachedWork` does not exist
- test: Should_AcceptAJobOfTheCallersQueue_WhenStartedFromAJobOfThatQueue (the caller's `AsyncLocal` flow is not inherited) — fails now: `DetachedWork` does not exist
- test: Should_Throw_WhenTheWorkIsNullOrItsWordsAreBlank (theory) — fails now: `DetachedWork` does not exist
</red>

### Implementation
```csharp
// src/Zerox.Core/Concurrency/DetachedWork.cs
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
            failures.Failed(failure, what);
        }
    }
}
```
```csharp
// tests/Zerox.Core.Tests/Concurrency/RecordedFailures.cs
public class RecordedFailures : IDetachedFailures
{
    private readonly Channel<(Exception Failure, string What)> _failed = Channel.CreateUnbounded<(Exception, string)>();
    public void Failed(Exception failure, string what) => _failed.Writer.TryWrite((failure, what));
    public ValueTask<(Exception Failure, string What)> NextAsync(CancellationToken ct) => _failed.Reader.ReadAsync(ct);
    public bool IsEmpty => !_failed.Reader.TryPeek(out _);
}
// a test: var failures = new RecordedFailures(); new DetachedWork(failures).Start(async () => { await Task.Yield(); throw new InvalidOperationException("boom"); }, "The sample work");
//         var (failure, what) = await failures.NextAsync(ct).AsTask().WaitAsync(Limit, ct); failure.Message.Should().Be("boom"); what.Should().Be("The sample work");
```
The general catch passes the gate as `OwnerQueue.Job<T>.RunAsync`'s does (CA1031 is not among this repository's errors).

If a test or a criterion fails, the cause is found with Protocol D — `${CLAUDE_PLUGIN_ROOT}/commands/mind-sets/debug-protocol.md`, read in full — before any change.

<success>
- [ ] A detached work that throws does not end the test process and its exception reaches the handler with its words
- [ ] Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && dotnet format zerox.csharp.core.slnx --verify-no-changes && ast-grep scan` → exit 0
- [ ] Block tests: `dotnet test --project tests/Zerox.Core.Tests --stop-on-fail on` → all pass
- [ ] Regression: `dotnet test --solution zerox.csharp.core.slnx --stop-on-fail on --filter-not-trait "Category=Integration"` → all pass
</success>
</block>

<block id="02-loops-on-detached-work">
## TDDAB-2: Run the periodic loops on detached work, a failed cycle reported and the next one run

<intro>
Capability used: `IDetachedWork`, `IDetachedFailures`, `RecordedFailures` of block 01 (mission's registry) — not
rewritten. `src/Zerox.Core/Scheduling/WorkingProcess.cs`: the constructor becomes
`WorkingProcess(IDetachedWork detached, IDetachedFailures failures, string name, Func<CancellationToken, Task> cycle, TimeSpan period, TimeProvider timeProvider)`;
`Start` starts `LoopAsync` with `detached.Start(…, Name)`; in `LoopAsync` a cycle's exception that is not the stop's
cancellation is handed to `failures.Failed(exception, Name)`, the cycle is not counted, and the loop waits for the next
tick. `src/Zerox.Core/Statistics/RemoteDataProvider.cs`: the constructor becomes
`RemoteDataProvider(IDetachedWork detached, IDetachedFailures failures, SeriesAggregator aggregator, TimeProvider timeProvider, TimeSpan period)`;
`CrawlAsync` started with `detached.Start(…, "The statistics' crawl")`, a `Collect` that throws handed to `failures`
and the next tick collected. Their header comments say the new behaviour. Every caller in `src/` and `tests/` of the two
constructors passes `new DetachedWork(failures)` and the same `failures` (find them with LSAI usages); the tests use
`RecordedFailures`. Tests: `tests/Zerox.Core.Tests/Scheduling/WorkingProcessTests.cs`,
`tests/Zerox.Core.Tests/Statistics/` (the provider's test file that exists).
Focused run: `dotnet test --project tests/Zerox.Core.Tests --filter-method "*Throws*"`
</intro>

<red>
- test: Should_HandTheFailureWithTheProcessName_WhenACycleThrows — fails now: `WorkingProcess` has no such constructor and lets the exception escape
- test: Should_RunTheNextCycleAtTheNextTick_WhenACycleThrows — fails now: the loop ends with the exception
- test: Should_NotCountTheCycle_WhenACycleThrows (`CyclesDone` stays, `LastCycle` unchanged) — fails now: the loop ends with the exception
- test: Should_EndWithoutAFailure_WhenStoppedWhileACycleRuns — the stop's cancellation is no failure — fails now: `WorkingProcess` has no such constructor
- test: Should_HandTheFailureAndCollectAtTheNextTick_WhenACollectThrows — a series whose update throws once — fails now: `RemoteDataProvider` has no such constructor and lets the exception escape
</red>

### Implementation
```csharp
// WorkingProcess.LoopAsync — the cycle
var start = _time.GetTimestamp();
try
{
    await _cycle(stop).ConfigureAwait(false);
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
    break;   // the stop cancelled the cycle in flight: the end it asked for, not a failure
}
catch (Exception failure)   // a cycle's failure is told; the process's next cycle runs
{
    _failures.Failed(failure, Name);
    continue;   // not counted; `continue` in a do/while goes to the tick's wait
}
// …the counters as today
```
`RemoteDataProvider.CrawlAsync`: `try { Collect(names, sent); } catch (Exception failure) { _failures.Failed(failure, CrawlWords); }`
inside the tick loop, `private const string CrawlWords = "The statistics' crawl";`. The provider's test adds to its aggregator a test series `ThrowingOnceSeries : ISeries` (in `RemoteDataProviderTests.cs`,
beside the helpers that file already has) whose `UpdateSince` throws on its first call and answers one point after; it is
added the way that file adds its series.

If a test or a criterion fails, the cause is found with Protocol D — `${CLAUDE_PLUGIN_ROOT}/commands/mind-sets/debug-protocol.md`, read in full — before any change.

<success>
- [ ] A cycle that throws no longer ends the process: it is handed to the failures with the process's name and the next cycle runs
- [ ] No caller of the two old constructors is left (the build proves it)
- [ ] Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && dotnet format zerox.csharp.core.slnx --verify-no-changes && ast-grep scan` → exit 0
- [ ] Block tests: `dotnet test --project tests/Zerox.Core.Tests --stop-on-fail on` → all pass
- [ ] Regression: `dotnet test --solution zerox.csharp.core.slnx --stop-on-fail on --filter-not-trait "Category=Integration"` → all pass
</success>
</block>

<block id="03-one-way-to-start-detached">
## TDDAB-3: Remove the static detached start: one way, and the documents say it

<intro>
After block 02 nothing in `src/` calls `OwnerQueue.StartDetached`. This block removes it from
`src/Zerox.Core/Concurrency/OwnerQueue.cs` (decision 4), changes the message of `RunAsync` to end with
"Start the work with IDetachedWork.Start.", moves the test `Should_AcceptAJobFromDetachedWork_WhenStartedWithStartDetached`
of `tests/Zerox.Core.Tests/Concurrency/OwnerQueueTests.cs` away (its behaviour is block 01's
`Should_AcceptAJobOfTheCallersQueue_WhenStartedFromAJobOfThatQueue`: the old test is deleted, not kept twice), and writes
the documents (decision 5): `CLAUDE.md` (the rule's sentence), `docs/catalog.md` (row 13 without `StartDetached`; row 14:
"Start work outside the caller's flow; an escaping exception is handed to a handler, the process goes on |
`IDetachedWork`, `DetachedWork`, `IDetachedFailures` | `Zerox.Core/Concurrency/DetachedWork.cs`"; the rows of
`WorkingProcess` and `RemoteDataProvider` say "a failed cycle is handed to the failures and the next one runs"),
`CHANGELOG.md` (Breaking: `OwnerQueue.StartDetached` removed → `IDetachedWork.Start`; the two constructors).
Focused run: `dotnet test --project tests/Zerox.Core.Tests --filter-method "*OwnQueue*"`
</intro>

<red>
- test: Should_NameTheDetachedWork_WhenAJobAwaitsAJobOfItsOwnQueue — the exception's message contains "IDetachedWork.Start" — fails now: the message names OwnerQueue.StartDetached
</red>

### Implementation
`OwnerQueue.RunAsync<T>`: `throw new InvalidOperationException("A job awaited a job of its own queue: it would wait for itself. Start the work with IDetachedWork.Start.");`
Delete the method `StartDetached` and its comment. The existing test of the own-queue refusal
(`…Should().ThrowAsync<InvalidOperationException>()`) gains nothing; the new test asserts `.WithMessage("*IDetachedWork.Start*")`.

If a test or a criterion fails, the cause is found with Protocol D — `${CLAUDE_PLUGIN_ROOT}/commands/mind-sets/debug-protocol.md`, read in full — before any change.

<success>
- [ ] `OwnerQueue` has no static start; the solution builds, so no caller is left
- [ ] `CLAUDE.md`, `docs/catalog.md`, `CHANGELOG.md` say the new shape
- [ ] Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && dotnet format zerox.csharp.core.slnx --verify-no-changes && ast-grep scan` → exit 0
- [ ] Block tests: `dotnet test --project tests/Zerox.Core.Tests --stop-on-fail on` → all pass
- [ ] Regression: `dotnet test --solution zerox.csharp.core.slnx --stop-on-fail on --filter-not-trait "Category=Integration"` → all pass
</success>
</block>

## Execution Order
01-detached-work              → no dependencies
02-loops-on-detached-work     → depends on 01
03-one-way-to-start-detached  → depends on 02
