§MBEL:5.0

# History

@archive::2026-10-30.md{01..10,verbatim}+2026-12-29.md{11,12,13,16,17,verbatim}

[2026-12-29 plugin-setup ✓]
✓.ai-agent submodule removed→plugin dev@ai-agent 2.33.0;/dev:j-setup:j-settings.md rewritten,plugin lint pack (.editorconfig,.ast-grep/),no format check (©User){05eed59}
✓12 findings of the pack fixed in code,¬suppressed{7d574be}:AsyncCommand kept its scope until the work ends (was a bug when a CanExecuteChanged handler throws),OwnerQueue disposes its cancellation source,ThrottlePump queues flushes,TestDatabase drops with EnsureDeletedAsync
✓gate-final:build 0/0,ast-grep✓,shellcheck✓,863✓+28 skip,PostgreSQL 77/179/120,0 failed
✓Memory Bank compacted
✓release v2.0.0:17-detached-work,BitMask streams+Resized,analyzer fixes;-warnaserror kept in every command (©User:0 warnings,0 errors)

## 2026-12-29 — 18-fixing-sealed-and-bugs
[TASK]
@state::CLOSE
@feature::18-fixing-sealed-and-bugs
@branch::feature/18-fixing-sealed-and-bugs
@plan::tasks/18-fixing-sealed-and-bugs/plan.md
@base::main=v2.0.0 (released 2026-12-29,origin+GitHub release)

[NEXT]
✓7/7 blocks executed{run-2612292115}→user runs /dev:j-close (@gate-final:PostgreSQL included)
!decided (©User 2026-12-29)::`sealed` leaves the code,¬new rule,¬gate change;virtual only where the plan names it (143 by pattern=reverted the same day);SearchSource() narrows the search only,¬by id
[18-fixing-sealed-and-bugs] (7 blocks)
✓01-open-classes::`sealed` gone from src+tests+README (242),CLAUDE.md+j-settings no longer ask for it;4 tests on derived classes;fast run 861✓,28 PostgreSQL-only skipped
✓02-detached-null-failures::constructor refuses null (ArgumentNullException);fast run 862✓
✓03-own-repository::Repository<T> public+virtual,context in `Db`;RepositoryFactory←scope's IServiceProvider;AddZeroxDb TryAdd→application's repository wins before|after;fast run 868✓
✓04-service-override-points::EntityService<T>.EditableFields (fields an update writes) + OutcomeOf<TResult>(Exception) (exception→status),both protected virtual;fast run 872✓
✓05-own-http-answers::ErrorHandlingMiddleware asks the application's IExceptionHandlers first (¬after the response started;a broken one logged→library's answer);ResultController.Answer virtual;fast run 880✓
✓06-own-openapi::ProblemResponses{ProblemSchema,CodeType,EveryAnswer} + LoadResults{EntityOf} public,own files;Sample.json unchanged;fast run 883✓
✓07-own-message-window::DialogService.CreateWindow+DefaultTitle protected virtual,MessageWindow public;fast run 886✓
✓gate-final:build 0/0,ast-grep✓,shellcheck✓,892✓+28 skip,PostgreSQL 83/184/131 (4 SQLite-only skipped),0 failed;merged in main{36df8a6}
?AddZeroxDb::its interceptor runs after the application's→one of the application runs also on a save swallowed by a unit of work;¬in the plan
✓release v3.0.0:18-fixing-sealed-and-bugs
✓chore/client-vulnerabilities:npm development packages of the sample client updated (ba9e969 recovered),npm audit 0;after v3.0.0,¬in the tag
