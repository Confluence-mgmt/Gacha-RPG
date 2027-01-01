#!/usr/bin/env bash
# The scripts the orchestrator works with, on a made-up origin in a temp folder.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_conflicts.py
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_check_parts.py
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_merge.py
ran '^Ran [1-9][0-9]* tests?' python3 -I scripts/tests/test_usage.py
