§MBEL:5.0

# Active task progress only

[18-fixing-sealed-and-bugs] (7 blocks)
✓01-open-classes::`sealed` gone from src+tests+README (242),CLAUDE.md+j-settings no longer ask for it;4 tests on derived classes;fast run 861✓,28 PostgreSQL-only skipped
✓02-detached-null-failures::constructor refuses null (ArgumentNullException);fast run 862✓
✓03-own-repository::Repository<T> public+virtual,context in `Db`;RepositoryFactory←scope's IServiceProvider;AddZeroxDb TryAdd→application's repository wins before|after;fast run 868✓
✓04-service-override-points::EntityService<T>.EditableFields (fields an update writes) + OutcomeOf<TResult>(Exception) (exception→status),both protected virtual;fast run 872✓
✓05-own-http-answers::ErrorHandlingMiddleware asks the application's IExceptionHandlers first (¬after the response started;a broken one logged→library's answer);ResultController.Answer virtual;fast run 880✓
✓06-own-openapi::ProblemResponses{ProblemSchema,CodeType,EveryAnswer} + LoadResults{EntityOf} public,own files;Sample.json unchanged;fast run 883✓
✓07-own-message-window::DialogService.CreateWindow+DefaultTitle protected virtual,MessageWindow public;fast run 886✓
