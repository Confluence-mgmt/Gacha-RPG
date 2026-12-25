#!/usr/bin/env bash
# The style options of T-025: text contrast 4.5 to 1, and a record for every picture. Python only, about a second.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^OK$' python3 art-src/style/checks/test_style_checks.py
ran 'asset_records_complete: ok' python3 art-src/style/checks/style_checks.py
