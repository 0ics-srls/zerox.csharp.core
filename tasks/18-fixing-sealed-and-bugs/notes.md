# Feature: 18-fixing-sealed-and-bugs

## Requirements
1. **An application can really extend the library** (all of it: `Zerox.Core`, `Zerox.Core.Avalonia`,
   `Zerox.Dnf`, `Zerox.Ef.*`), without workarounds. Every `sealed` and every `internal` is analyzed; the ones
   that prevent a correct extension are proposed to the user, type by type, with the reason.
   - Where there is a real reason to extend, the extension is complete: `sealed`/`internal` go, the right
     points become `virtual`/`protected`, and the DI honours the application's class (e.g. deriving
     `Repository<T>` to change `Query()` alone, and `IRepositoryFactory` uses the derived one too; today it
     does `new Repository<T>(db)`).
2. **No class is `sealed`**: it goes everywhere, in `src/`, `tests/` and the README's examples.
   - `CLAUDE.md` no longer says "`internal sealed` by default". No rule and no check is added (user, 2026-12-29).
   - `internal` is not removed everywhere: only where it prevents extending (point 1).
3. **Bug**: `DetachedWork` refuses a null `IDetachedFailures` in its constructor (`ArgumentNullException`),
   with its test, as `WorkingProcess` and `RemoteDataProvider` already do. Today null is accepted and the
   first work that fails stops the process.

## Analysis
**Facts** (read in the code; proved on a scratch copy of the repository)
- 52 `public sealed` types, 20 `internal` types in `src/`; 157 `sealed` in `tests/`.
- Every `sealed` of `src/` removed: build with 0 warnings, 0 errors (a probe violation does fail that build), fast
  tests 857 passed, 28 skipped, 0 failed. No code depends on a class being closed.
- `HierId`, `SeriesGroup`, `SessionInterceptor`, `ThrottlePump` have only private constructors, `CancellationScope`
  and `FastProperty` only internal ones: nobody outside can derive them, with or without `sealed`. `BitMask` compares
  its bits and its `Equals(BitMask)` is not virtual: a derived class does not break it by itself. So no class
  needs `sealed` (this corrects the example given in BRAINSTORM).
- `DetachedWork(IDetachedFailures failures)` does not check null; `WorkingProcess` and `RemoteDataProvider` do.
- LSAI's index still names two test files that exist neither on disk nor in git (`OwnRepositoryTests`,
  `ExtensionTests`): stale index, usages confirmed with grep.

**Workarounds found in the applications** (assetforge-server)
| Where | What it rewrites | What closes the road in the library |
|---|---|---|
| `AppService.UpdateAsync` | the whole body of the base update, to let only `Name` change | `EntityService<T>.UpdateAsync` takes `EntityFields.Editable<T>()`, no override point |
| `AppService.CreateAsync` | opens a `Faulted` result to turn a unique violation into `Conflict` | the exception → status mapping is inside `RunAsync`, not overridable |
| `StorageUnavailableFilter` | an MVC filter for one exception → 503 | `ErrorHandlingMiddleware`: a fixed list of exceptions |
| `V2Document` / `V2Responses` | a copy of the problem schema and of the error responses | `ZeroxOpenApi.Responses` is `private sealed` |
| `UsageRecordsPage` | a page type by hand, only to document a load | `ZeroxOpenApi.LoadResults` is private and knows only `EntityController<T>` |

In assetforge none is proved: its dialogs are a layer of its own, richer than `DialogService`.

**Rules that apply**
- code-principles 1.9: "A base that cannot be extended gets copied"; 1.5: "A new case is new code behind the contract; the code using the contract is not edited".
- principles 1.1: "The goal is ours, the mechanism is the platform's"; 4.1: errors are translated "once, in one place".
- code-principles 4.4: "Private by default. Only what must be public is public: every public element is a commitment to its consumers."
- data 2: "A constraint the storage enforces is a domain error, not a crash."; testing 1.5: "A test goes through the public surface".
- CLAUDE.md: misuse is an `ArgumentException` (so the null guard stays, although `language.md` §4 would leave it to the compiler: the project's own classes do it); XML comments on the public surface of `Zerox.Ef.*`; the catalog in the same commit.

## Inventory — capabilities and where they already live
| Capability | In the project | Outside | Decision |
|---|---|---|---|
| Refuse a null failures handler | `ArgumentNullException.ThrowIfNull` in `WorkingProcess`, `RemoteDataProvider` constructors | .NET | reuse |
| Read and write a table, one method changed | `src/Zerox.Ef/Db/Repository.cs` `Repository<T>`, internal sealed | — | extend: public, virtual members |
| Give the application's repository for a type decided at run time | `RepositoryFactory` does `new Repository<T>(db)` (its only `new`, LSAI + grep) | the container's own resolution: a closed registration wins over the open generic | extend: ask the scope |
| Register a default the application can replace | `AddZeroxDomain` uses `TryAdd` | `Microsoft.Extensions.DependencyInjection.Extensions` | reuse the same way in `AddZeroxDb` |
| The fields a client may write | `EntityFields.Editable<T>()` | — | reuse, as the default of an override point |
| An exception becomes a status | the catches of `EntityService<T>.RunAsync` | — | extend: the mapping becomes an override point |
| An application's exception becomes an HTTP answer | `ErrorHandlingMiddleware`, fixed list; grep `IExceptionHandler` in `src/`: no match | ASP.NET Core `IExceptionHandler` (+ `AddExceptionHandler<T>()`) | reuse the platform's contract: the middleware asks the registered handlers first |
| An outcome becomes HTTP | `ResultController.Answer` | — | extend: virtual |
| The errors in the OpenAPI document | `ZeroxOpenApi.Responses`, private | — | extend: public class, override points |
| A load's typed result in the document | `ZeroxOpenApi.LoadResults`, private | — | extend: public class, override point |
| Message window with the application's look and words | `DialogService` + `MessageWindow` (internal, "OK"/"Cancel" fixed) | — | extend |

## Code Organization
1. **Shared with what exists**: everything; no new project, no new capability. Classes are opened where they are.
2. **Owners and what opens**
   - `Zerox.Core/Concurrency`: `DetachedWork` refuses null.
   - `Zerox.Ef/Db`: `Repository<T>` public, open, the members of `IRepository<T>` virtual, `protected IDbContext Db`;
     `RepositoryFactory` asks the scope for `IRepository<T>`; `AddZeroxDb` registers the two ports with `TryAdd`.
   - `Zerox.Ef/Domain`: `EntityService<T>` gets `protected virtual IReadOnlyCollection<string> EditableFields` and
     `protected virtual OpResult<TResult> OutcomeOf<TResult>(Exception failure)`, called by `RunAsync`.
   - `Zerox.Ef/Api`: the error middleware (still internal) asks the registered `IExceptionHandler`s first;
     `ResultController.Answer` virtual; the two OpenAPI transformers become public classes in files of their own.
   - `Zerox.Core.Avalonia/Dialogs`: `MessageWindow` public; `DialogService` gets `protected virtual` for the
     window it creates and for the default title.
   - Everything else: only `sealed` goes. In `Zerox.Core` behaviour is already extended through contracts and
     delegates (`IJob`/`JobBase`, `ISeries`, `ISeriesKeys<T>`, cycles, rules): no `virtual` without a need.
3. **Contracts the consumers see**: unchanged (`IRepository<T>`, `IRepositoryFactory`, `IEntityService<T>`,
   `IDialogService`); the application injects its class by registering it. Nothing breaks: the surface only grows.
4. **Not owned / stays internal, with the reason**
   - `DbSession`, `UnitOfWork`, `MassiveOpHandler`, `SessionInterceptor`, `SessionScopeCheck`: they hold the
     transaction and the async-only rule; the public contracts `IUnitOfWork`, `IMassiveOpHandler<T>` are the way in.
   - `EntityPaths`, `LoadConversion`, `NumberOrStringJsonConverter`: the bridge to DevExtreme.
   - `CancelCommand`, `UiProgress`, `CommandParameter`, `ThrottlePump`, `PendingChange`, `ScopeChildren`,
     `SeriesWindow`: details with no use outside their class.
   - The applications adapt by their own plan.
5. **Mechanism**: override points on the base classes (open/closed) where the application derives already;
   the platform's `IExceptionHandler` for exceptions → HTTP (one handler per case).
   `RepositoryFactory` receives the scope's `IServiceProvider`: the one exception to "no DI container inside the
   components" (user's yes, 2026-12-29), because the type is known only at run time; it is internal, part of the
   registration, with the reason above the class.
6. **`sealed`**: none stays, in `src/`, `tests/` and the README; the gate does not change.

**Earlier the same day** the work was done twice and reverted by the user (reflog: 9385e8c, 8dff978, 21a16fe): the first
attempt made 143 methods virtual by a pattern. Here a `virtual` has its reason, one by one.
**Not a bug, by the user's word**: `SearchSource()` narrows the search only; get, update and delete by id are another thing.
**Seen, not in this work**: `AddZeroxDb` adds its interceptor after the application's, so one of the application runs also on a
save a unit of work swallows, and cannot tell it.

## TDDAB Rules Applied
- "Each TDDAB must be understandable with ZERO context" → every block names its files, the present code it changes and the trap met in the analysis.
- "a body appears only when it is itself a decision of the analysis" → signatures and one-line logic; only the order of the error middleware is written out.
- "Must cover ALL cases: happy path, edge cases, error conditions, boundaries" → each override point has its use, and the case where the application does not use it.
- "A test whose reason cannot be written passes already" → no test for what already works (a handler that is ignored after the response started is proved together with one that is asked).
- "Merge non-testable setup into first TDDAB implementation" → `CLAUDE.md`, `j-settings.md` and the README examples change in block 01, with the classes they speak of.
- "Features MUST be decomposed into blocks bottom-up by layer" → Core, Db, Domain, Api (errors, then document), then the UI.
- "`@gate-final` is not in a plan" → PostgreSQL and the whole gate run at `/dev:j-close`.

**At close, in the Memory Bank**: `systemPatterns.md` `!visibility` still speaks of `sealed`.

## Status
- [x] Requirements gathered
- [x] Code analyzed
- [x] Inventory done
- [x] Organization approved
- [x] Plan reviewed
- [ ] Development done (/dev:j-cvm-exec-plan)
- [ ] Closed (/dev:j-close)
