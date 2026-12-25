#!/usr/bin/env bash
# Layout of the C# files, and no key or password in the files or in any old commit. Then the proof that it can turn red.
set -euo pipefail
. scripts/check.d/lib.sh
python3 -I tools/hygiene/hygiene.py check
ran '^Ran [1-9][0-9]* tests' python3 -I tools/hygiene/test_hygiene.py
