§MBEL:5.0

# CURRENT TASK ONLY — overwrite, do not append

[TASK]
@state::PLAN
@feature::18-fixing-sealed-and-bugs
@branch::feature/18-fixing-sealed-and-bugs
@plan::tasks/18-fixing-sealed-and-bugs/plan.md
@base::main=v2.0.0 (released 2026-12-29,origin+GitHub release)

[NEXT]
@plan reviewed::7 blocks,approved by /dev:j-review-plan→user runs /dev:j-cvm-exec-plan,then /dev:j-close
!decided (©User 2026-12-29)::`sealed` leaves the code,¬new rule,¬gate change;virtual only where the plan names it (143 by pattern=reverted the same day);SearchSource() narrows the search only,¬by id

[OPEN]
?DetachedWork::constructor ¬guards null IDetachedFailures→process stops at the first failure;fixed by block 02 of the plan
?AddZeroxDb::its interceptor runs after the application's→one of the application runs also on a save swallowed by a unit of work;¬in the plan
?assetforge::breaks when its submodule pointer moves past 17:OwnerQueue.StartDetached (25 places,16 files)→IDetachedWork.Start;WorkingProcess (2) takes detached+failures first;adapts by its own plan
?CcV3::adapts to EntityService<T> by its own plan
?charts::own stage,see techContext [NOT PORTED]
