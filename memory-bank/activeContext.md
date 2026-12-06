§MBEL:5.0

# CURRENT TASK ONLY — overwrite, do not append

[17-DETACHED-WORK]
@state::DONE✓{run-202612061150 3/3 blocks,FINAL REVIEW✓:build 0/0,format✓,ast-grep✓,solution 883 = 855✓+28 skip,0 failed}{branch committed,¬pushed;close with /dev:j-close (final gate+PostgreSQL,merge,push)}
@feature::17-detached-work (detached work hands its failure to a handler)
@branch::feature/17-detached-work (from main e69b70b;local,¬pushed)
@plan::tasks/17-detached-work/{notes,plan}.md{TDDAB#3}
@why::©User 2026-12-06:OwnerQueue.StartDetached = async-void pool item → an exception escaping the work STOPS THE PROCESS;WorkingProcess+RemoteDataProvider start their loops with it;rule::an unexpected exception reaches the handler of its piece (records it,tells it),the application goes on
!decisions::IDetachedWork.Start(Func<Task> work,string what)+IDetachedFailures.Failed(Exception failure,string what) in Zerox.Core.Concurrency;DetachedWork(IDetachedFailures) the one implementation,public¬sealed;an exception escaping the work (before|after its first await) → Failed once,the process goes on;OperationCanceledException escaping = the work's end,¬handed;WorkingProcess+RemoteDataProvider take IDetachedWork (first ctor param)+IDetachedFailures (second):a cycle that throws is handed,the next cycle runs at the next tick,¬counted in CyclesDone/LastCycle/MeanCycle;OwnerQueue.StartDetached removed,RunAsync's message names IDetachedWork.Start;CLAUDE.md rule+catalog rows 13–14+CHANGELOG Breaking
[DECISIONS DURING EXECUTION-01]
>test-01::"hands nothing" by IsEmpty right after the work's signal is ¬deterministic ← mutation check (OCE catch removed):red 1/30 (the test's continuation ran before the hand-over);now the work's own task is awaited → IsEmpty → a failing work started after that end must be the FIRST recorded failure (probe) → 60/60 red under both mutations (OCE catch removed;failure handed for every work)
!test-01::null work in the guard theory = `null!` in the TEST only (pack rule no-null-forgiving:tests out of scope,"a guard test passes null into a non-nullable parameter");src has no `!`
!found-01::DetachedWork does ¬guard a null IDetachedFailures (plan's reference has no guard and no test) → NullReferenceException inside the detached item at the first failure = the process stops;reported,¬fixed
[DECISIONS DURING EXECUTION-02]
>ctor-02::the two new constructors guard their two new parameters (ArgumentNull detached+failures) in the style of the guards already there (name,cycle,period,timeProvider | aggregator,timeProvider,period);no test covers them,as none covers the existing ones
>test-02::WorkingProcessTests.NextCycleAsync had no deadline → returns Task<long> within Limit (5 s),existing call sites unchanged;RecordedFailures lives in Zerox.Core.Tests.Concurrency (using needed from Scheduling/Statistics tests)
@verified-02::mutations each turned exactly its test red 5/5:cycle exception escapes the loop → RunTheNextCycleAtTheNextTick;failed cycle counted → NotCountTheCycle;stop's cancellation handed over → EndWithoutAFailure;collect escapes the crawl → HandTheFailureAndCollectAtTheNextTick
[DECISIONS DURING EXECUTION-03]
>doc-03::CHANGELOG had only [1.0.0] (version.build still 0) → new [Unreleased] section:Zerox.Core entries (detached work as a service;the two loops) + Breaking (OwnerQueue.StartDetached removed → IDetachedWork.Start;the two constructors take detached+failures first);CLAUDE.md rule "No exception is hidden" + "work started detached hands an escaping exception to IDetachedFailures (the process goes on)";catalog rows 13 (¬StartDetached),14 (IDetachedWork,DetachedWork,IDetachedFailures),29+53 ("a failed cycle is handed to the failures and the next one runs")
>test-03::OwnerQueueTests.Should_AcceptAJobFromDetachedWork_WhenStartedWithStartDetached deleted (same behaviour as DetachedWorkTests.Should_AcceptAJobOfTheCallersQueue_WhenStartedFromAJobOfThatQueue);+Should_NameTheDetachedWork_WhenAJobAwaitsAJobOfItsOwnQueue (red first:the message named OwnerQueue.StartDetached)
!plan-03::the block's focused filter is "*OwnQueue*" (¬ *OwnerQueue*):it matches 3 tests by their names (…OwnQueue…) and works;reported,¬changed
!consumer-03::assetforge (parent repository,read-only lookup,¬touched) calls OwnerQueue.StartDetached at 25 places in 16 files (Assetforge.Domain,Api,Runner) and new WorkingProcess(name,cycle,period,time) at 2 (Domain/Storage/Place.cs:82,Runner/RunnerLink.cs:172),new RemoteDataProvider at 0 → it breaks when its submodule pointer moves to this branch;it adapts by its own plan

[16-VALUES-ON-LOAD-OPTIONS]
@state::DONE✓{run-202611261451 3/3 blocks,FINAL REVIEW✓}{branch committed,¬pushed;close with /dev:j-close (final gate+PostgreSQL,merge,push)}
@feature::16-values-on-load-options
@branch::feature/16-values-on-load-options (from feature/15-hierid-parent-name)
@plan::tasks/16-values-on-load-options/{notes,plan}.md{TDDAB#3}
@why::©User 2026-11-26 (from carta-modelli,consumer by submodule):"ValuesAsync deve accettare lo stesso dataloadoptions";EntityService<T>.ValuesAsync took no options and read Repository.Query()→skipped SearchSource() (a narrowed service leaked the values of every row)
!decisions©User::one way only:ValuesAsync(column,LoadOptions)+POST values/{column} with body,GET removed (breaking,README);new branch so earlier consumers keep theirs
!design::only Filter of the options is read (grid options sent as they are);answer = TextValue(Value,Count) new in Ef.Core (©User:"abbiamo anche la cardinalità");values = Search.LoadAsync grouped on the column (keys+counts),on SearchSource(),at most MaxTake;old DistinctTextValues.ValuesAsync(query,column,ct) removed (one implementation)
!review::written in a session of carta-modelli;LSAI ¬ready there (needs dotnet restore)→symbols read from source,low confidence;j-review-plan ¬run on this plan
[DECISIONS DURING EXECUTION-01]
>fixed-01::empties excluded BY THE FILTER,not after the take ← DevExtreme's Take bounds the GROUPS and null/"" come first in key order (measured:Take=2 returned only the null+"" groups;sketch's Take=maxTake+in-memory filter answered an EMPTY list);DistinctTextValues.ValuesAsync adds [column,"<>",""] and [column,"<>",null] to the client's filter (AND,binary form) so Take in SQL bounds the values themselves;counts unchanged (a null/empty row has no value)
!env-01::ast-grep rules were missing in this checkout (.ai-agent submodule uninitialized,.claude links absent)→git submodule update --init .ai-agent + junction .claude/lint-rules→.ai-agent/.claude/lint-rules;ast-grep scan 0
[DECISIONS DURING EXECUTION-03]
>fixed-03::HTTP filter of values answered 400 (validator's ConditionForm) ← FilterOf's JsonElement check was TOP-LEVEL only:the client's filter arrives as JsonElements,DistinctTextValues nests it inside its own conditions → the mixed list skipped the DevExtreme deserialization road;fix in LoadConversion:HasJsonElement recursive + internal BoundFilter(IReadOnlyList<object?>?)→IReadOnlyList<object?>? (the one binding road,DRY),DistinctTextValues passes its combined filter through it
!doc-03::README step 5 POST values/{column}+Breaking (feature/16) paragraph beside the feature/11 one;catalog row EntityController<T> updated

[13-STANDS-ALONE]
@why::©User 2026-11-06 "sto aspettando per partire con progetto nuovo con smgen e zerox":fresh clone+new project with real submodules
>fixed::suspend from another thread between the ring's look and the run reported a false job failure,and TickAsync threw "MainQueue is Suspended" (seen once in 804 tests under a profiler):JobBase.ExecuteAsync decides under its lock,suspended→false (no exception,as a delayed job before its time);Running still throws
>added::README "Use it from a project"
@verified::fresh clone:build,format,807 (779+28 PostgreSQL only),test-postgres on port 53714,pack;new project:build,test,format;merged by fast-forward into main (©User)
!note::tools/verify.sh step 4+ast-grep need .ai-agent setup,¬on a fresh clone;tools/test-postgres.sh default port 55432 lies in the Windows dynamic range

[TASK]
@state::DONE✓{run-20261103-zerox11 6/6,FINAL REVIEW✓}{branch committed,¬pushed}
@feature::11-entity-service (the service layer:EntityService<T>,OpResult<T>,contracts in Core)
@branch::feature/11-entity-service (from feature/10-db-row-version;local,¬pushed)
@plan::tasks/11-entity-service/{notes,index,01-core-domain,02-sample-api}.md{TDDAB#6,parsePlan✓,review✓ (LSAI+xmp4),plan commit 23c18e6}
@block::06✓+FINAL-REVIEW✓{verify.sh[1-3]✓ build,format,781/781;[4/4] lint-run.sh missing here→ast-grep pack rules 0;test-postgres 73/145/100 on port 53714}
@consumer::CcV3 (submodule externals/zerox.csharp.core) adapts by its own plan after this one (TaskItemService:EntityService<TaskItem>,TS client machine,ITaskItemTriggers removed)

[WHY]
©User 2026-10-31 (CcV3 redesign interview)::Zerox.Ef has no service layer (EntityController<T> talks to IRepository<T>:search,CRUD,404/409);an Avalonia UI reuses nothing;entity logic has no place
!decisions::OpResult<T>{Ok,Created,Deleted,NotFound,Conflict,Invalid,Failed,Faulted};Faulted carries ALL exceptions (cancellation too);Failed = domain refused,no HTTP meaning,controller→400;contracts in Zerox.Ef.Core with own load types (Core zero deps);EntityService<T> derivable,registered for every entity,derived services registered too;¬generic SM API (server firing = a case's own service)
!decisions-PROPOSE 2026-11-03::Faulted rethrown by the controller to ErrorHandlingMiddleware (one place logs/500);problem Code stays from the status (Failed→InvalidRequest);LoadOptions copies EVERY DevExtreme member (wire unchanged,schema renamed DataSourceLoadOptionsBase→LoadOptions)
@measured::DevExtreme 5.1.0 LoadResult writes totalCount/groupCount always (-1 default),summary JsonIgnore WhenWritingDefault;Group count/summary same → Loaded/LoadGroup mirror it

[DECISIONS DURING EXECUTION]
!doc::EntityService doc names AddZeroxDomain/AddEntityService as text (a cref to a type not yet written breaks the build)
>deviation-05::MergeInto declares 204+404 only (plan:also 400) ← ZeroxOpenApi documents the 400 on every operation with "The request is invalid: the detail says why."; an explicit 400 replaced it with "Bad Request" → Sample.json unchanged
>fixed-06::wire kept as DevExtreme reads it ← DevExtreme binds Filter with its internal ListConverter and GroupInterval with its internal NumericAndStringConverter (JsonConverter attributes,measured by reflection on 5.1.0):Core GroupingInfo.GroupInterval [JsonConverter(NumberOrStringJsonConverter)] (internal,BCL;schema untyped as before),Domain LoadConversion.FilterOf passes a JSON filter (JsonElements) through DevExtreme's own deserialization of DataSourceLoadOptionsBase (reuse,¬rewrite);tests LoadTypesTests.Should_BindANumericGroupInterval,LoadConversionTests.Should_ReadAJsonFilterAsDevExtremeDoes
!env::tools/test-postgres.sh default port 55432 lies in the Windows dynamic port range → taken by an outbound connection (netstat TIME_WAIT) → every PostgreSQL test "connection refused" (2 runs);ZEROX_EF_POSTGRES_PORT=53714 → green;script unchanged (report to ©User)
!lsai::index keeps deleted files (CustomerMerge.cs) until reopened → absence proved by ls+git
!env::ast-grep in this checkout → scratch sgconfig with CcV3's .claude/lint-rules (_shared+csharp),same rules (.claude links missing here)

[NEXT]
?CcV3 plan:TaskItemService:EntityService<TaskItem> (server fire example),TS client machine (generated compact),ITaskItemTriggers removed,frontend body() LoadOptions,zerox pointer→feature/11-entity-service (push zerox first,©User)

[12-MASSIVE-WITH-RETRY]
@state::DONE✓{branch feature/12-massive-with-retry from feature/11-entity-service,¬pushed until ©User says}
@why::CcV3 05 found OpenMassiveAsync broken on a context with EnableRetryOnFailure:transaction opened outside the execution strategy→first ExecuteUpdate throws "does not support user-initiated transactions";no zerox test ever used a retrying strategy
>added::IRepository<T>.RunMassiveAsync(work,ct){CreateExecutionStrategy().ExecuteAsync:open,work,commit;throw=rollback;transient=rolled back+run again with a new handler};OpenMassiveAsync refused at once when RetriesOnFailure,naming RunMassiveAsync;MassiveRunTests#8 (RetryingStrategy via ReplaceService<IExecutionStrategyFactory>);catalog row
@verified::verify.sh [1-3] build 0/0,format,789/789;[4/4] lint-run.sh missing here→ast-grep with CcV3's pack rules 0;test-postgres port 53714:81/145/100
