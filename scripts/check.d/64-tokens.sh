#!/usr/bin/env bash
# tokens_only: no screen has a color, a size of letters or a font of its own (design add-on 4.4). The tests of the parts and of their
# tokens run with the others in 50-client.sh.
set -euo pipefail
. scripts/check.d/lib.sh
kit=client/Assets/Game/UiKit/Check~
ran 'Ran [1-9][0-9]* tests' python3 -B "$kit/test_tokens_only.py"
ran '^tokens_only: ok' python3 -I "$kit/tokens_only.py" client/Assets/Game
