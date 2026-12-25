#!/usr/bin/env bash
# The style options of T-025: text contrast 4.5 to 1, tap areas of 44 points, a record for every picture, a sound token file,
# and no picture older than what it was drawn from. A few seconds.
set -euo pipefail
. scripts/check.d/lib.sh
export PYTHONDONTWRITEBYTECODE=1
ran '^OK$' python3 art-src/style/checks/test_style_checks.py
ran 'asset_records_complete: ok' python3 art-src/style/checks/style_checks.py
# The measurement proves itself in a real browser. GitHub's machine has Chrome, ours the one of Playwright.
browser=${CHROME_BIN:-}
for b in google-chrome google-chrome-stable chromium chromium-browser "$HOME"/.cache/ms-playwright/chromium-*/chrome-linux*/chrome "${PLAYWRIGHT_BROWSERS_PATH:-/opt/pw-browsers}"/chromium-*/chrome-linux*/chrome; do
  [ -n "$browser" ] || browser=$(command -v "$b" || true)
done
[ -n "$browser" ] || { echo "check: FAILED (no Chrome or Chromium here. Install one or set CHROME_BIN)"; exit 1; }
profile=$(mktemp -d)
ran 'data-proof="measure: ok, 12 texts' timeout 60 "$browser" --headless --no-sandbox --disable-gpu --user-data-dir="$profile" --window-size=500,1400 \
  --dump-dom "file://$PWD/art-src/style/checks/measure_cases.html#alone"
