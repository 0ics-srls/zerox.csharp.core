§MBEL:5.0

# CURRENT TASK ONLY — overwrite, do not append

[TASK]
@state::IDLE;no active task;features 01..17 merged in main{origin,tag v1.0.0;17+BitMask streams after it=CHANGELOG Unreleased}
!push::commits from 7d574be on are local on main,¬pushed (2026-12-29)

[NEXT] (©User 2026-12-29)
?1 remove `sealed` from the classes (own work,/dev:j-new-feature)::then @closed-classes: none + drop --off=no-sealed-class{j-settings.md @lint-astgrep+@gate-final,tools/verify.sh},CLAUDE.md rule `internal sealed`→`internal`,README examples
?2 new release::CHANGELOG Unreleased has Breaking changes (OwnerQueue.StartDetached removed,constructors of WorkingProcess+RemoteDataProvider)

[OPEN]
?DetachedWork::constructor ¬guards null IDetachedFailures→NullReferenceException in the detached item at the first failure=process stops;reported,¬fixed
?assetforge::breaks when its submodule pointer moves past 17:OwnerQueue.StartDetached (25 places,16 files)→IDetachedWork.Start;WorkingProcess (2) takes detached+failures first;adapts by its own plan
?CcV3::adapts to EntityService<T> by its own plan
?charts::own stage,see techContext [NOT PORTED]
