#!/usr/bin/env bash
# Every check of the repository, in order, with progress [k/4]; stops at the first that fails.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
TOTAL=3

step() {   # step <k> <name> <function>
  echo "[$1/$TOTAL] $2"
  if "$3"; then
    echo "[$1/$TOTAL] ok"
  else
    echo "[$1/$TOTAL] FAILED"
    exit 1
  fi
}

build() { dotnet build zerox.csharp.core.slnx -warnaserror; }
tests() { dotnet test --solution zerox.csharp.core.slnx; }
# the rules of sgconfig.yml (the ai-agent pack, copied to .ast-grep/; closed classes are allowed here); ast-grep missing is a failure:
# a check that cannot run proves nothing
astgrep() {
  if ! command -v ast-grep >/dev/null 2>&1; then echo "ast-grep is not installed"; return 1; fi
  ast-grep scan --off=no-sealed-class
}

step 1 build build
step 2 tests tests
step 3 ast-grep astgrep
