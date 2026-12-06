# 17-detached-work — notes

## The owner's words (2026-12-06, in assetforge's recovery, `tasks/65-recovery/roadmap.md` step 1)
- "zerox è nostra, va fatta bene" — asked whether the fix of detached work that stops the process belongs in zerox.
- assetforge's rule 5: an unexpected exception reaches the handler of its piece, which logs it and tells it; the
  application goes on.

## The cause
`OwnerQueue.StartDetached` runs the work as an async-void pool item with no catch: by design "an exception escaping the
work stops the process". assetforge calls it in 25 places; `WorkingProcess` and `RemoteDataProvider` start their loops
with it and have no catch for a cycle.

## The four answers
1. Whose is it: starting work nobody awaits is the concurrency's (`Zerox.Core/Concurrency`); what a failure means is the
   consumer's (its handler).
2. Solved inside its block: yes — `Zerox.Core` only; the consumers pass their handler.
3. Two owners mixed: today the start decides the process's fate; separated — the start hands over, the handler decides.
4. The rules: zerox `CLAUDE.md` "No exception is hidden" (the sentence is completed), constructor injection only,
   principles 4.2 (no error swallowed: recorded once, where it is handled).

## Code Organization
- Shared: `IDetachedWork`, `IDetachedFailures`, `DetachedWork` in `src/Zerox.Core/Concurrency/DetachedWork.cs`, owner
  `Zerox.Core`. Consumers: `WorkingProcess`, `RemoteDataProvider` (by constructor), assetforge (its composition gives
  the handler).
- Mechanism: a strategy behind one contract (`IDetachedFailures`) — code-principles §2.2.
- Not owned here: what a consumer's entity does with its own state after a failure.

## Inventory — capabilities and where they already live
- Start work outside the caller's flow → `OwnerQueue.StartDetached` (static, stops the process): replaced, not kept beside.
- A supervisor told of a failed job → `JobQueue(name, onJobError)` / `JobScheduler.Errors` (`src/Zerox.Core/Scheduling`):
  the ring of scheduled jobs, another capability (searched: "onJobError", "JobError"); not reused for free work.
- A failure handler for free detached work → none (searched `src/Zerox.Core` for "Failed(", "Unhandled", "Detached").
