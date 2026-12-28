#!/usr/bin/env bash
# What makes the files for phones, without Unity: the search for keys, what Google asks, and how Unity's Android part gets onto the machine.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^Ran [1-9][0-9]* tests' python3 -I tools/phone/test_phone.py
