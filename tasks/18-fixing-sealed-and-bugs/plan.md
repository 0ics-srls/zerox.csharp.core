# TDDAB Plan: An application can extend the library
**Date:** 2026-12-29

<mission>
zerox.csharp.core is the reusable C# core of 0ics (.NET 10, C# 14, solution `zerox.csharp.core.slnx`), consumed by
applications as a git submodule with project references. Projects: `src/Zerox.Core` (no UI), `src/Zerox.Core.Avalonia`
(Avalonia 12.1.4), `src/Zerox.Dnf`, and the database → API family `src/Zerox.Ef/{Core,Db,Domain,Api}` (projects
`Zerox.Ef.Core` … `Zerox.Ef.Api`, each references the one before). Tests: `tests/Zerox.Core.Tests`,
`tests/Zerox.Core.Avalonia.Tests`, `tests/Zerox.Dnf.Tests`, `tests/Zerox.Ef/{Db,Domain,Api}` (project files
`Zerox.Ef.<Part>.Tests.csproj` in those folders), xunit.v3 + AwesomeAssertions on the Microsoft Testing Platform. The
three Ef test projects run on SQLite in memory; a test that needs a row version is skipped there and runs on PostgreSQL.
Every production project gives its internals to its `*.Tests` project (`InternalsVisibleTo`): a derived class in a test
proves that its base is public only when the derived class is itself `public` (a public class cannot have an internal base).

The goal: an application extends the library by deriving or registering its own class, and copies nothing. Found in an
application today: a service that rewrites the whole base update to narrow the fields a client may change; one that opens a
`Faulted` result to make it a `Conflict`; an MVC filter written to answer 503 for one exception; a copy of the OpenAPI
problem schema; a page type written by hand to document a load.

Decided by the owner (do not reopen):
1. Classes are open: no `sealed` on a class or a record, in `src/`, in `tests/`, in the README's examples. No exception.
2. `internal` stays the default; a type becomes public only where an application extends it: `Repository<T>`,
   `MessageWindow`, the two OpenAPI transformers `ProblemResponses` and `LoadResults`.
3. These stay internal: `DbSession`, `UnitOfWork`, `MassiveOpHandler<T>`, `SessionInterceptor`, `SessionScopeCheck` (they hold
   the transaction and the async-only rule), `RepositoryFactory`, `ErrorHandlingMiddleware`, `EntityPaths`,
   `LoadConversion`, and the small types of the commands and of the throttling.
4. A `virtual` is added only at the points this plan names. In `Zerox.Core` nothing becomes virtual: behaviour is extended
   there through its contracts and delegates.
5. `RepositoryFactory` receives the scope's `IServiceProvider`: the one exception to "no DI container inside the
   components", because the entity type is known only at run time. The reason is written above the class.
6. An application's exception becomes an HTTP answer through the platform's
   `Microsoft.AspNetCore.Diagnostics.IExceptionHandler`, not through a mechanism of ours.
7. No public signature that exists changes or disappears: the surface only grows.

## Shared Capabilities
| Capability (what it does) | Owner (path + symbol) | Consumed by |
|---|---|---|
| A real web application for a test, with services of its own | `tests/Zerox.Ef/Api/TestHost.cs`: `TestHost.StartAsync` — EXISTS, extended in block 05 with the services | blocks 05, 06 |

## Design principles
- KISS (code-principles.md 1.1): one override point per need found; no options object, no new registration method.
- DRY (1.2, principles.md 2.1): the base keeps the one implementation; the application writes only its difference.
- SRP (1.4): the two OpenAPI transformers that become public live in a file each; the session keeps the transaction.
- OCP (1.5): a new exception → HTTP answer is one more registered `IExceptionHandler`; the middleware is not edited.
- LSP (1.6): an override keeps the promise of its base, and the XML comment of each override point says it.
- ISP (1.7): no contract grows; `IRepository<T>`, `IRepositoryFactory`, `IEntityService<T>`, `IDialogService` stay as they are.
- DIP (1.8): consumers keep receiving the contracts; the application's class arrives by its registration.
- A base that cannot be extended gets copied (1.9): the reason of the whole plan.

## Code rules
- A RED test fails: it does not compile, because what it uses does not exist yet, or it runs and fails. Run it and read the result — do not work it out. A test that passes is not a RED: change its data (a date, an id, an input), never its assertions, run it again, and name it in the answer. Nothing is written to make a RED compile: no stand-in type, no local interface, no cast, no edit of generated code — testing-principles.md 1.1, 2.1
- The plan ends with 0 errors and 0 warnings. Nothing is pre-existing: what is problematic is declared in this mission; any other failure met during the execution — a test, a warning, the environment — is fixed in FIX with Protocol D — principles.md 6.1
- GREEN, EXECUTE and FIX: write the code, build it, run the focused tests, and fix what the compiler, the analyzers and the tests report. Do not simulate them in the reasoning: a red build costs seconds, a long reasoning costs minutes — principles.md 7.1
- Everything in the repository is English; test names `Should_<Outcome>_When<Condition>` — `CLAUDE.md`
- No `sealed` on any class or record written here, tests included — code-principles.md 1.9
- The public surface of `Zerox.Ef.*` carries XML comments (CS1591 is an error); an overridden or implemented member uses `/// <inheritdoc/>` — `CLAUDE.md`
- Library code awaits with `ConfigureAwait(false)` (CA2007); UI code returns to the UI thread, `ConfigureAwait(true)` — `CLAUDE.md`
- Misuse is an `ArgumentException`; an unexpected exception is never swallowed: in a web request it is logged and answered 500 — `CLAUDE.md`
- No `!`, no `#pragma warning disable`, no `#nullable disable` in `src/` — code-principles.md 3.3, overlays/csharp/language.md §1
- A constructor calls no virtual member (CA2214) — `.editorconfig`
- Tests go through the public surface; no test sleeps; async calls take `TestContext.Current.CancellationToken` — testing-principles.md 1.5, 4.5
- A change of the public surface updates `docs/catalog.md` in the same block, and `CHANGELOG.md` under `## [Unreleased]` — `CLAUDE.md`
- Symbols are looked up with the mcp__lsai__* tools; their index can still name `OwnRepositoryTests` and `ExtensionTests`, two files that do not exist.

## Commands
Every command runs from the repository root; one that needs another folder runs in a subshell — `(cd web && npm test)` — so the next one still starts from the root.
- Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && ast-grep scan --globs '!externals/**' --globs '!**/Migrations/**' --globs '!**/*.Designer.cs' --globs '!**/*.g.cs' --globs '!**/*.g.i.cs' --globs '!**/*.generated.cs' --globs '!**/*.feature.cs' --off=no-sealed-class`
- Regression: `dotnet test --solution zerox.csharp.core.slnx --filter-not-trait "Category=Integration" --stop-on-fail on`
- No criterion needs a running service.
</mission>

<block id="01-open-classes">
## TDDAB-1: Open every class to inheritance

<intro>
Removes `sealed` from every class and record of `src/` and `tests/` (about 80 in `src/`, 157 in `tests/`) and from the examples of
`README.md`. `CLAUDE.md` says today "`internal sealed` by default", and `j-settings.md` repeats it in `@closed-classes`: both stop
saying it. No rule is added and no check changes: the gate, `tools/verify.sh` and the lint keys stay as they are (owner's
decision). Proved on a copy of the repository: with every `sealed` gone the build has 0 warnings and the fast tests pass.
New test files: `tests/Zerox.Core.Tests/Statistics/DerivedSeriesTests.cs`, `tests/Zerox.Core.Tests/Validation/DerivedRulesTests.cs`,
`tests/Zerox.Core.Avalonia.Tests/Commands/DerivedCommandTests.cs`, `tests/Zerox.Ef/Domain/DerivedExceptionTests.cs`.
Focused run: `dotnet test --project tests/Zerox.Core.Tests/Zerox.Core.Tests.csproj --filter-method "*Derived*" && dotnet test --project tests/Zerox.Core.Avalonia.Tests/Zerox.Core.Avalonia.Tests.csproj --filter-method "*Derived*" && dotnet test --project tests/Zerox.Ef/Domain/Zerox.Ef.Domain.Tests.csproj --filter-method "*Derived*"`
</intro>

<red>
- test: Should_GiveTheDerivedSeries_WhenTheAggregatorIsAskedForItsType — a class deriving `DataSeries<DateTime, double>` with a member of its own, registered in a `SeriesAggregator`, comes back from `Get<TSeries>` as itself — fails now: `DataSeries<TKey, TValue>` is sealed (CS0509)
- test: Should_ApplyTheRulesOfTheDerivedSet_WhenTheSubjectIsValidated — a class deriving `ValidationRules<T>` that adds its rules in its constructor, given to a `Validator<T>`: a broken rule gives its error — fails now: `ValidationRules<T>` is sealed (CS0509)
- test: Should_RunItsWork_WhenADerivedCommandIsExecuted — a class deriving `AsyncCommand<T>` that passes its work and its label to the base — fails now: `AsyncCommand<T>` is sealed (CS0509)
- test: Should_AnswerInvalidWithTheReason_WhenTheOperationThrowsADerivedInvalidRequest — an application's exception deriving `InvalidRequestException`, thrown in an operation of an `EntityService<T>`, becomes `OpStatus.Invalid` with its message — fails now: `InvalidRequestException` is sealed (CS0509)
</red>

### Implementation
```bash
# the modifier alone, on the tracked C# files; a comment line is left as it is
git ls-files -z 'src/*.cs' 'tests/*.cs' | xargs -0 perl -pi -e 's/\bsealed (?=(partial |abstract )?(class|record)\b)//g unless m{^\s*//}'
```
- `README.md`: the examples lose `sealed` (`Customer`, `SampleDbContext`, `CustomerService`, `OrdersController`, `CustomersController`, `ReportsController`).
- `CLAUDE.md`, the rule "Constructor injection only…": "`internal sealed` by default, `public` is a decision" becomes "`internal` by default, `public` is a decision". Nothing is added.
- `j-settings.md`: `@closed-classes: allowed`, without the sentence that follows it today. No other key changes.
- `CHANGELOG.md`, `## [Unreleased]`: every class is open to inheritance.
- Trap: `HierId`, `SeriesGroup`, `CancellationScope`, `FastProperty` have no public constructor and stay so: only the modifier goes.
- Tests: the command's test runs through `HeadlessUi.RunAsync` as `AsyncCommandTests` does; the service's test uses `TestDb` as `EntityServiceTests` does, with a derived service that opens `RunAsync` to the test.

A failure that says its own cause is fixed and run again. When the cause is not evident, or the first fix did not work, it is found with Protocol D — `${CLAUDE_PLUGIN_ROOT}/commands/mind-sets/debug-protocol.md`, read in full — before any other change.

<success>
- [ ] No class or record is sealed: `ast-grep scan --filter '^no-sealed-class$' src tests` → exit 0
- [ ] `CLAUDE.md`, `j-settings.md` and `README.md` no longer tell to seal a class
- [ ] Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && ast-grep scan --globs '!externals/**' --globs '!**/Migrations/**' --globs '!**/*.Designer.cs' --globs '!**/*.g.cs' --globs '!**/*.g.i.cs' --globs '!**/*.generated.cs' --globs '!**/*.feature.cs' --off=no-sealed-class` → exit 0
- [ ] Block tests: `dotnet test --project tests/Zerox.Core.Tests/Zerox.Core.Tests.csproj --stop-on-fail on && dotnet test --project tests/Zerox.Core.Avalonia.Tests/Zerox.Core.Avalonia.Tests.csproj --stop-on-fail on && dotnet test --project tests/Zerox.Ef/Domain/Zerox.Ef.Domain.Tests.csproj --stop-on-fail on` → all pass
- [ ] Regression: `dotnet test --solution zerox.csharp.core.slnx --filter-not-trait "Category=Integration" --stop-on-fail on` → all pass
</success>
</block>

<block id="02-detached-null-failures">
## TDDAB-2: Refuse detached work without a failures handler

<intro>
Bug: `DetachedWork(IDetachedFailures failures)` (`src/Zerox.Core/Concurrency/DetachedWork.cs`, a primary constructor) accepts
null. The first work that fails then calls `failures.Failed(…)` on null inside the last `catch` of a thread-pool item: the
`NullReferenceException` escapes and the process stops, which is what the class exists to prevent.
Capability reused: `ArgumentNullException.ThrowIfNull`, as the constructors of `WorkingProcess`
(`src/Zerox.Core/Scheduling/WorkingProcess.cs`) and `RemoteDataProvider` (`src/Zerox.Core/Statistics/RemoteDataProvider.cs`) do.
Test: `tests/Zerox.Core.Tests/Concurrency/DetachedWorkTests.cs` (exists).
Focused run: `dotnet test --project tests/Zerox.Core.Tests/Zerox.Core.Tests.csproj --filter-method "*Should_Throw_WhenTheFailuresHandlerIsNull*"`
</intro>

<red>
- test: Should_Throw_WhenTheFailuresHandlerIsNull — `new DetachedWork(null!)` is an `ArgumentNullException` naming `failures` — fails now: the constructor accepts null
</red>

### Implementation
```csharp
// src/Zerox.Core/Concurrency/DetachedWork.cs
public class DetachedWork(IDetachedFailures failures) : IDetachedWork
{
    private readonly IDetachedFailures _failures = failures ?? throw new ArgumentNullException(nameof(failures));
    // the form AggregableSources uses with its primary constructor; RunAsync hands the failure to _failures
}
```
`CHANGELOG.md`, `## [Unreleased]`, a `### Fixed` entry.

A failure that says its own cause is fixed and run again. When the cause is not evident, or the first fix did not work, it is found with Protocol D — `${CLAUDE_PLUGIN_ROOT}/commands/mind-sets/debug-protocol.md`, read in full — before any other change.

<success>
- [ ] A `DetachedWork` cannot exist without its handler
- [ ] Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && ast-grep scan --globs '!externals/**' --globs '!**/Migrations/**' --globs '!**/*.Designer.cs' --globs '!**/*.g.cs' --globs '!**/*.g.i.cs' --globs '!**/*.generated.cs' --globs '!**/*.feature.cs' --off=no-sealed-class` → exit 0
- [ ] Block tests: `dotnet test --project tests/Zerox.Core.Tests/Zerox.Core.Tests.csproj --stop-on-fail on` → all pass
- [ ] Regression: `dotnet test --solution zerox.csharp.core.slnx --filter-not-trait "Category=Integration" --stop-on-fail on` → all pass
</success>
</block>

<block id="03-own-repository">
## TDDAB-3: Use the application's repository everywhere

<intro>
`src/Zerox.Ef/Db/Repository.cs` holds `Repository<T>`, the one implementation of `IRepository<T>` (`Zerox.Ef.Core`): internal,
no virtual member, its context in a private field. `src/Zerox.Ef/Db/RepositoryFactory.cs` (internal, primary constructor
`(IDbContext db)`) answers `For<T>()` with `new Repository<T>(db)`, so it ignores a repository the application registered; so
does `LastWriterWins` (`src/Zerox.Ef/Domain/LastWriterWins.cs`), which works through the factory. `AddZeroxDb`
(`src/Zerox.Ef/Db/ServiceCollectionExtensions.cs`) registers both with `AddScoped`, so it wins over an open generic registered before it.
Capability reused: the container's own resolution (a closed registration wins over the open generic) and `TryAdd`, as
`AddZeroxDomain` (`src/Zerox.Ef/Domain/ServiceCollectionExtensions.cs`) does.
New test file: `tests/Zerox.Ef/Db/DerivedRepositoryTests.cs`, on `TestDb` and the entities `Item` and `Box` of `tests/Zerox.Ef/Db/TestDb.cs`; each
test builds its provider with `AddZeroxDb<TestDbContext>(o => Db.Use(o))` plus its own registration. Its derived repositories are `public` classes.
Focused run: `dotnet test --project tests/Zerox.Ef/Db/Zerox.Ef.Db.Tests.csproj --filter-class "*DerivedRepositoryTests"`
</intro>

<red>
- test: Should_ReadThroughTheDerivedRepository_WhenItIsRegisteredForOneEntity — a repository of `Item` whose `Query` leaves out the items with quantity 0, registered as `IRepository<Item>`: the injected one hides them — fails now: `Query` is not virtual and a public class cannot derive the internal `Repository<T>`
- test: Should_LeaveTheOtherEntitiesOnTheLibrarysRepository_WhenOneIsDerived — `IRepository<Box>` is a `Repository<Box>` in that same provider — fails now: the file does not compile, the derived repository has no public base
- test: Should_GiveTheDerivedRepository_WhenTheFactoryIsAskedForItsEntity — `IRepositoryFactory.For<Item>()` is the scope's own `IRepository<Item>`, the same instance — fails now: the factory builds a `Repository<Item>` of its own
- test: Should_UseTheDerivedRepositoryForEveryEntity_WhenItIsRegisteredBeforeAddZeroxDb — an open generic of the application — fails now: `AddZeroxDb` registers over it
- test: Should_UseTheDerivedRepositoryForEveryEntity_WhenItIsRegisteredAfterAddZeroxDb — fails now: the file does not compile, the derived repository has no public base
- test: Should_WriteOnlyOnApply_WhenTheDerivedRepositorySavesInsideAUnitOfWork — the session's rules hold for a derived class that overrides `AddAsync` and calls its base — fails now: `AddAsync` is not virtual
</red>

### Implementation
```csharp
// src/Zerox.Ef/Db/Repository.cs
/// <summary>…the port written once over the context; derive it to change one operation of an entity, and register the derived class as IRepository of that entity…</summary>
public class Repository<T> : IRepository<T> where T : class, IEntity
{
    public Repository(IDbContext db);                 // the null check and the UseZeroxSession check stay as they are
    protected IDbContext Db { get; }                  // replaces the private field
    public virtual IQueryable<T> Query(bool tracked = false);   // every member of IRepository<T> becomes virtual, /// <inheritdoc/>
}
// src/Zerox.Ef/Db/RepositoryFactory.cs — still internal; the comment says why it receives the provider (decision 5) and that
// the scope's repositories all work on the scope's one context
internal class RepositoryFactory(IServiceProvider scope) : IRepositoryFactory
{
    public IRepository<T> For<T>() where T : class, IEntity;    // scope.GetRequiredService<IRepository<T>>()
}
// src/Zerox.Ef/Db/ServiceCollectionExtensions.cs, AddZeroxDb: the two ports with TryAdd / TryAddScoped
// (Microsoft.Extensions.DependencyInjection.Extensions); the registration of the context and of IDbContext is untouched
```
- Trap: the private helpers `RowVersion()` and `TryRowVersion(…)` stay private; the constructor calls no virtual member.
- The test of `RepositoryTests` that expects the `*UseZeroxSession*` error and `Should_ShareTheContext_WhenTheFactoryMakesARepository` stay green unchanged.
- `docs/catalog.md`: the row of `IRepository<T>`, the row of `IRepositoryFactory` and the row of `AddZeroxDb` say how an application puts its own repository. `README.md`, step 3 of "Building on the database foundation": one sentence and the one-line registration `builder.Services.AddScoped<IRepository<Customer>, CustomerRepository>();`. `CHANGELOG.md`.

A failure that says its own cause is fixed and run again. When the cause is not evident, or the first fix did not work, it is found with Protocol D — `${CLAUDE_PLUGIN_ROOT}/commands/mind-sets/debug-protocol.md`, read in full — before any other change.

<success>
- [ ] An application that overrides one method of `Repository<T>` gets it from the injection and from `IRepositoryFactory`
- [ ] Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && ast-grep scan --globs '!externals/**' --globs '!**/Migrations/**' --globs '!**/*.Designer.cs' --globs '!**/*.g.cs' --globs '!**/*.g.i.cs' --globs '!**/*.generated.cs' --globs '!**/*.feature.cs' --off=no-sealed-class` → exit 0
- [ ] Block tests: `dotnet test --project tests/Zerox.Ef/Db/Zerox.Ef.Db.Tests.csproj --stop-on-fail on && dotnet test --project tests/Zerox.Ef/Domain/Zerox.Ef.Domain.Tests.csproj --stop-on-fail on` → all pass
- [ ] Regression: `dotnet test --solution zerox.csharp.core.slnx --filter-not-trait "Category=Integration" --stop-on-fail on` → all pass
</success>
</block>

<block id="04-service-override-points">
## TDDAB-4: Let a service narrow the fields and name its failures

<intro>
`src/Zerox.Ef/Domain/EntityService.cs`, `EntityService<T>`, the public base of an entity's service, closes two roads:
`UpdateAsync` always writes `EntityFields.Editable<T>()` (`src/Zerox.Ef/Domain/EntityFields.cs`), and `RunAsync` (protected,
not virtual) holds in its catches the one translation of an exception into a status: `InvalidRequestException` → Invalid,
`StaleVersionException` → Conflict, `DbUpdateConcurrencyException` when `OptimisticLockConflict.Is` → Conflict with
"The row was changed by another user.", anything else, cancellation included → Faulted.
Capability reused: `EntityFields.Editable<T>()` is the default of the new point; the translation is moved, not written again.
New test file: `tests/Zerox.Ef/Domain/DerivedServiceTests.cs`, on `TestDb` and the entities `Item` and `Box` of `tests/Zerox.Ef/Domain/TestDb.cs`.
Focused run: `dotnet test --project tests/Zerox.Ef/Domain/Zerox.Ef.Domain.Tests.csproj --filter-class "*DerivedServiceTests"`
</intro>

<red>
- test: Should_WriteOnlyTheNamedFields_WhenTheServiceNarrowsTheEditableFields — an update that changes `Name` and `Quantity` of an `Item`, on a service that names only `Name`: the stored `Quantity` is the old one, the stored `Name` the new one — fails now: `EditableFields` does not exist
- test: Should_AnswerItsOwnStatus_WhenTheServiceTranslatesAFailedSave — `CreateAsync` of an `Item` whose `BoxId` names no box (the foreign key refuses it: `DbUpdateException`), on a service that translates it into a Conflict with its reason — fails now: `OutcomeOf` does not exist and the answer is Faulted
- test: Should_KeepTheBaseTranslation_WhenTheServiceTranslatesOnlyItsOwnFailure — in that same service an `InvalidRequestException` is still Invalid with its message — fails now: `OutcomeOf` does not exist
- test: Should_AnswerFaultedWithTheException_WhenTheServiceLeavesTheFailureToTheBase — in that same service an `InvalidOperationException` is Faulted and carries it — fails now: `OutcomeOf` does not exist
</red>

### Implementation
```csharp
// src/Zerox.Ef/Domain/EntityService.cs
/// <summary>The names of the fields an update writes: every field a client may write; a service that lets fewer change overrides it.</summary>
protected virtual IReadOnlyCollection<string> EditableFields { get; }          // => EntityFields.Editable<T>()

/// <summary>…the outcome of an exception an operation threw; a service with a failure of its own overrides it and leaves the others to the base; it does not throw…</summary>
protected virtual OpResult<TResult> OutcomeOf<TResult>(Exception failure);     // the present catches of RunAsync, as one switch
// UpdateAsync: Repository.Update(entity, EditableFields)
// RunAsync: one catch (Exception failure) → OutcomeOf<TResult>(failure); it stays the one place where an exception becomes an outcome
```
- Trap: the xml comment of `RunAsync` describes the translation; it moves to `OutcomeOf` and `RunAsync` refers to it. `SaveUnlessMissingAsync` does not change.
- `docs/catalog.md`, the row of `EntityService<T>`: the two points. `CHANGELOG.md`.

A failure that says its own cause is fixed and run again. When the cause is not evident, or the first fix did not work, it is found with Protocol D — `${CLAUDE_PLUGIN_ROOT}/commands/mind-sets/debug-protocol.md`, read in full — before any other change.

<success>
- [ ] A service changes the fields of an update, or the status of a failure, by overriding one member
- [ ] The tests of `EntityServiceTests` pass unchanged
- [ ] Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && ast-grep scan --globs '!externals/**' --globs '!**/Migrations/**' --globs '!**/*.Designer.cs' --globs '!**/*.g.cs' --globs '!**/*.g.i.cs' --globs '!**/*.generated.cs' --globs '!**/*.feature.cs' --off=no-sealed-class` → exit 0
- [ ] Block tests: `dotnet test --project tests/Zerox.Ef/Domain/Zerox.Ef.Domain.Tests.csproj --stop-on-fail on` → all pass
- [ ] Regression: `dotnet test --solution zerox.csharp.core.slnx --filter-not-trait "Category=Integration" --stop-on-fail on` → all pass
</success>
</block>

<block id="05-own-http-answers">
## TDDAB-5: Let an application answer its own failures over HTTP

<intro>
`src/Zerox.Ef/Api/ErrorHandlingMiddleware.cs` (internal, primary constructor `(RequestDelegate next, IProblemDetailsService problems,
ILogger<ErrorHandlingMiddleware> logger)`, put first in the pipeline by `UseZeroxErrorHandling`) knows a fixed list of
exceptions: lock conflict and `StaleVersionException` → 409, `InvalidRequestException` → 400, the client gone → no answer, anything
else → logged as an error, 500; a started response is aborted. `src/Zerox.Ef/Api/ResultController.cs` has
`protected ActionResult Answer<TValue>(OpResult<TValue> result)`, not virtual.
Capability reused: the platform's `Microsoft.AspNetCore.Diagnostics.IExceptionHandler`
(`ValueTask<bool> TryHandleAsync(HttpContext, Exception, CancellationToken)`), registered by the application with the
platform's `AddExceptionHandler<T>()` (singletons, asked in the order they are added). The library registers none.
Tests: new file `tests/Zerox.Ef/Api/ExceptionHandlerTests.cs`; `tests/Zerox.Ef/Api/ResultControllerTests.cs` (exists). `TestHost.StartAsync(Action<WebApplication> map)`
in `tests/Zerox.Ef/Api/TestHost.cs` gains an optional second parameter that adds services.
Focused run: `dotnet test --project tests/Zerox.Ef/Api/Zerox.Ef.Api.Tests.csproj --filter-class "*ExceptionHandlerTests" --filter-class "*ResultControllerTests"`
</intro>

<red>
- test: Should_AnswerAsTheApplicationSays_WhenItsHandlerHandlesTheException — an exception of the application, its handler writes 503 with `Retry-After`: the client gets both — fails now: the middleware asks no handler and answers 500
- test: Should_AnswerAsTheApplicationSays_WhenItsHandlerHandlesAnExceptionTheLibraryKnows — an `InvalidRequestException` a handler answers 422 — fails now: the answer is 400
- test: Should_AnswerAsTheLibrary_WhenEveryHandlerLeavesTheException — two handlers that return false: both were asked, in the order they were added, and the answer is the library's 500 — fails now: no handler is asked
- test: Should_NotAskTheNextHandler_WhenOneHandlesTheException — fails now: no handler is asked
- test: Should_Answer500AndLogBothFailures_WhenAHandlerThrows — the log holds the handler's exception and the request's — fails now: only the request's is logged
- test: Should_AskTheHandlersOnlyWhileAnAnswerCanBeWritten — of a request that fails before the response starts and one that fails after its first bytes went out, only the first exception reaches the handler — fails now: no handler is asked
- test: Should_AnswerItsOwnStatus_WhenAControllerOverridesAnswer — a controller that answers `OpStatus.Failed` with 422 and leaves the others to the base — fails now: `Answer` is not virtual
</red>

### Implementation
```csharp
// src/Zerox.Ef/Api/ErrorHandlingMiddleware.cs — still internal; one more constructor parameter: IEnumerable<IExceptionHandler> handlers
public async Task InvokeAsync(HttpContext context);
// try: next, then ZeroxSessionScope.ThrowIfOpenAsync, as today
// catch (OperationCanceledException) when the client is gone → logged as information, as today; it comes BEFORE the handlers
// catch (Exception failure) → if (!await HandledByTheApplicationAsync(context, failure)) await AnswerAsync(context, failure)

private async Task<bool> HandledByTheApplicationAsync(HttpContext context, Exception failure);
// response started → false, nobody is asked; each handler in order with context.RequestAborted, true at the first that returns true;
// a handler that throws: OperationCanceledException with the client gone → logged as information, true;
// anything else → logged as an error, false (the library answers the request's own exception)

private async Task AnswerAsync(HttpContext context, Exception failure);   // the present catches, as one switch: same statuses, words and log levels
// src/Zerox.Ef/Api/ResultController.cs
protected virtual ActionResult Answer<TValue>(OpResult<TValue> result);
```
- Trap: an exception thrown inside a `catch` is not caught by the other catches of the same `try`: that is why the handler's own cancellation is handled where it is called.
- Trap: a public controller in the test assembly enters the Sample's OpenAPI document and changes `tests/Zerox.Ef/Api/Sample/openapi/Sample.json`: the controller of the `Answer` test is a private nested class, as `ProbeController` in that file.
- The comment above the middleware and the xml comment of `UseZeroxErrorHandling` (`src/Zerox.Ef/Api/ApplicationBuilderExtensions.cs`) say that the application's handlers are asked first.
- `docs/catalog.md`: the rows of `UseZeroxErrorHandling` and `ResultController`. `CHANGELOG.md`: also that an `IExceptionHandler` an application had already registered is now called.

A failure that says its own cause is fixed and run again. When the cause is not evident, or the first fix did not work, it is found with Protocol D — `${CLAUDE_PLUGIN_ROOT}/commands/mind-sets/debug-protocol.md`, read in full — before any other change.

<success>
- [ ] An application answers an exception of its own by registering an `IExceptionHandler`, and no exception leaves the middleware
- [ ] The tests of `ErrorHandlingTests` pass unchanged
- [ ] Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && ast-grep scan --globs '!externals/**' --globs '!**/Migrations/**' --globs '!**/*.Designer.cs' --globs '!**/*.g.cs' --globs '!**/*.g.i.cs' --globs '!**/*.generated.cs' --globs '!**/*.feature.cs' --off=no-sealed-class` → exit 0
- [ ] Block tests: `dotnet test --project tests/Zerox.Ef/Api/Zerox.Ef.Api.Tests.csproj --stop-on-fail on` → all pass
- [ ] Regression: `dotnet test --solution zerox.csharp.core.slnx --filter-not-trait "Category=Integration" --stop-on-fail on` → all pass
</success>
</block>

<block id="06-own-openapi">
## TDDAB-6: Document the application's own errors and loads

<intro>
`src/Zerox.Ef/Api/ZeroxOpenApi.cs` holds, as private nested classes, the transformers `AddZeroxOpenApi` registers on the
default document. Two of them an application has to copy: `Responses` (every action's 400 and 500, the statuses of the `EntityController<T>` actions, every
error as the one `ProblemDetails` schema completed with `Code` — `ApiErrorCode` — and `errors`) and `LoadResults` (the load of an
`EntityController<T>` documented as `LoadResultOf<T>`; its static `EntityOf(Type?)` finds the entity in the base types).
This block moves them out as public classes, `ProblemResponses` and `LoadResults`, each in its file, with override points. An application adds its derived one to a document with
the platform's `AddOperationTransformer<T>()`; `AddZeroxOpenApi` keeps registering the library's.
New test file: `tests/Zerox.Ef/Api/OpenApiExtensionTests.cs`, on `TestHost.StartAsync(map, services)` of `tests/Zerox.Ef/Api/TestHost.cs` (its second, optional parameter adds services), which maps the controllers
and `MapOpenApi()`, and reads the document `own` at `/openapi/own.json`.
Focused run: `dotnet test --project tests/Zerox.Ef/Api/Zerox.Ef.Api.Tests.csproj --filter-class "*OpenApiExtensionTests"`
</intro>

<red>
- test: Should_DocumentTheLoadWithItsEntity_WhenTheApplicationNamesTheEntityOfItsAction — an action of a `ResultController` that answers `Loaded`, in a document with a class deriving `LoadResults`: its 200 is `LoadResultOfDoc`, whose rows are `Doc` — fails now: `LoadResults` is private
- test: Should_DocumentEveryErrorWithTheApplicationsCodes_WhenTheProblemIsItsOwn — a class deriving `ProblemResponses` with a schema name and an enum of codes of its own: the errors refer to that schema and its `Code` to that enum — fails now: `ProblemResponses` does not exist
- test: Should_DocumentTheApplicationsAnswersOnEveryAction_WhenItAddsAStatus — a 401 with its words beside the 400 and the 500 of the base — fails now: `ProblemResponses` does not exist
</red>

### Implementation
```csharp
// src/Zerox.Ef/Api/ProblemResponses.cs — the class Responses of ZeroxOpenApi, moved with its comment and its private helpers
public class ProblemResponses : IOpenApiOperationTransformer
{
    protected virtual string ProblemSchema { get; }                                       // nameof(ProblemDetails)
    protected virtual Type CodeType { get; }                                              // typeof(ApiErrorCode): the enum of the member Code
    protected virtual IReadOnlyList<(int Status, string Description)> EveryAnswer { get; }  // 400 and 500, with today's words
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken);
}
// src/Zerox.Ef/Api/LoadResults.cs — the class LoadResults of ZeroxOpenApi, moved
public class LoadResults : IOpenApiOperationTransformer
{
    /// <summary>The entity the action lists, null when the action is not a load…</summary>
    protected virtual Type? EntityOf(ControllerActionDescriptor action);   // the action Load of an EntityController<T> → T; it takes in the check of the action's name
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken);
}
```
- `ZeroxOpenApi` keeps `GroupSchema`, `ResultSchema(Type)` and the other four transformers, private; `AddZeroxOpenApi` registers the two public classes at the same places in the order.
- The schema of the problem is looked up and stored under `ProblemSchema`, the enum under `CodeType.Name`.
- Trap: the test's controller is public (the platform finds only public controllers), so it carries `[ApiExplorerSettings(GroupName = "own")]`: the default document leaves out an action of another group, and `Sample.json` does not change. The document `own` sets `ShouldInclude` to that group alone.
- `docs/catalog.md`: the row of `AddZeroxOpenApi` and a row for the two classes. `CHANGELOG.md`.

A failure that says its own cause is fixed and run again. When the cause is not evident, or the first fix did not work, it is found with Protocol D — `${CLAUDE_PLUGIN_ROOT}/commands/mind-sets/debug-protocol.md`, read in full — before any other change.

<success>
- [ ] An application documents its own codes, statuses and loads by overriding a member, copying no schema
- [ ] `git diff --exit-code -- tests/Zerox.Ef/Api/Sample/openapi/Sample.json` → no difference
- [ ] Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && ast-grep scan --globs '!externals/**' --globs '!**/Migrations/**' --globs '!**/*.Designer.cs' --globs '!**/*.g.cs' --globs '!**/*.g.i.cs' --globs '!**/*.generated.cs' --globs '!**/*.feature.cs' --off=no-sealed-class` → exit 0
- [ ] Block tests: `dotnet test --project tests/Zerox.Ef/Api/Zerox.Ef.Api.Tests.csproj --stop-on-fail on` → all pass
- [ ] Regression: `dotnet test --solution zerox.csharp.core.slnx --filter-not-trait "Category=Integration" --stop-on-fail on` → all pass
</success>
</block>

<block id="07-own-message-window">
## TDDAB-7: Show messages in the application's own window and words

<intro>
`src/Zerox.Core.Avalonia/Dialogs/DialogService.cs`: `DialogService(Func<Window?>? owner = null)`, the implementation of
`IDialogService`, builds `new MessageWindow(kind, title, message)` in a private method and takes the title, when the caller gives none, from
a private static `DefaultTitle(MessageKind)` ("Notice", "Warning", "Error", "Confirm"). `src/Zerox.Core.Avalonia/Dialogs/MessageWindow.cs` is internal, its
buttons say "OK" and "Cancel". An application that wants other words or another look rewrites the whole service, with its owner, its modality and
its UI thread.
Test: `tests/Zerox.Core.Avalonia.Tests/Dialogs/DialogServiceTests.cs` (exists: it finds the window through the internal event `Opened`, which stays, and runs in `HeadlessUi.RunAsync`).
Focused run: `dotnet test --project tests/Zerox.Core.Avalonia.Tests/Zerox.Core.Avalonia.Tests.csproj --filter-class "*DialogServiceTests"`
</intro>

<red>
- test: Should_ShowTheApplicationsWindow_WhenTheServiceCreatesItsOwn — a public service that overrides `CreateWindow` with a window whose buttons say "Yes" and "No": that window is shown, and a click on "Yes" answers true — fails now: `CreateWindow` does not exist and `MessageWindow` is internal
- test: Should_ShowTheApplicationsTitle_WhenTheCallerGivesNone — `DefaultTitle` overridden for a question — fails now: `DefaultTitle` is private
- test: Should_KeepTheCallersTitle_WhenTheServiceHasItsOwnDefaults — fails now: the file does not compile, `DefaultTitle` cannot be overridden
</red>

### Implementation
```csharp
// src/Zerox.Core.Avalonia/Dialogs/DialogService.cs
protected virtual MessageWindow CreateWindow(MessageKind kind, string title, string message);   // called on the UI thread
protected virtual string DefaultTitle(MessageKind kind);                                        // no longer static
// src/Zerox.Core.Avalonia/Dialogs/MessageWindow.cs
public class MessageWindow : Window   // its members stay as they are: OkButton, CancelButton, Kind, Message, Result
```
- The two buttons are public properties already: a derived service sets their `Content`, a derived window changes the rest.
- `docs/catalog.md`: the row of the dialogs names `MessageWindow` and the two points. `CHANGELOG.md`.

A failure that says its own cause is fixed and run again. When the cause is not evident, or the first fix did not work, it is found with Protocol D — `${CLAUDE_PLUGIN_ROOT}/commands/mind-sets/debug-protocol.md`, read in full — before any other change.

<success>
- [ ] An application changes the window, its words or its titles by overriding one method; owner, modality and UI thread stay the library's
- [ ] Gate: `dotnet build zerox.csharp.core.slnx -warnaserror && ast-grep scan --globs '!externals/**' --globs '!**/Migrations/**' --globs '!**/*.Designer.cs' --globs '!**/*.g.cs' --globs '!**/*.g.i.cs' --globs '!**/*.generated.cs' --globs '!**/*.feature.cs' --off=no-sealed-class` → exit 0
- [ ] Block tests: `dotnet test --project tests/Zerox.Core.Avalonia.Tests/Zerox.Core.Avalonia.Tests.csproj --stop-on-fail on` → all pass
- [ ] Regression: `dotnet test --solution zerox.csharp.core.slnx --filter-not-trait "Category=Integration" --stop-on-fail on` → all pass
</success>
</block>

## Execution Order
01-open-classes              → no dependencies
02-detached-null-failures    → depends on 01
03-own-repository            → depends on 01
04-service-override-points   → depends on 01
05-own-http-answers          → depends on 01
06-own-openapi               → depends on 01, 05
07-own-message-window        → depends on 01
