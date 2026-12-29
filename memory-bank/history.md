§MBEL:5.0

# History

@archive::2026-10-30.md{01..10,verbatim}+2026-12-29.md{11,12,13,16,17,verbatim}

[2026-12-29 plugin-setup ✓]
✓.ai-agent submodule removed→plugin dev@ai-agent 2.33.0;/dev:j-setup:j-settings.md rewritten,plugin lint pack (.editorconfig,.ast-grep/),no format check (©User){05eed59}
✓12 findings of the pack fixed in code,¬suppressed{7d574be}:AsyncCommand kept its scope until the work ends (was a bug when a CanExecuteChanged handler throws),OwnerQueue disposes its cancellation source,ThrottlePump queues flushes,TestDatabase drops with EnsureDeletedAsync
✓gate-final:build 0/0,ast-grep✓,shellcheck✓,863✓+28 skip,PostgreSQL 77/179/120,0 failed
✓Memory Bank compacted
✓release v2.0.0:17-detached-work,BitMask streams+Resized,analyzer fixes;-warnaserror kept in every command (©User:0 warnings,0 errors)
