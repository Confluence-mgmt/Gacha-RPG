#!/usr/bin/env bash
# The scripts the orchestrator works with, on a made-up origin in a temp folder. Side by side: they start many small programs and wait for them.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_conflicts.py & conflicts=$!
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_check_parts.py & parts=$!
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_lint.py & lint=$!
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_merge.py & merge=$!
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_proof.py & proof=$!
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_together.py & together=$!
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_usage.py & usage=$!
code=0
for one in $conflicts $parts $lint $merge $proof $together $usage; do wait "$one" || code=1; done
exit $code
