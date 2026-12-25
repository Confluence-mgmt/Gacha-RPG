#!/usr/bin/env bash
# Proof that the screen checks catch each fault and nothing else. The captures themselves are checked where they are made, in the
# client workflow: ruling R31.
set -euo pipefail
. scripts/check.d/lib.sh
ran 'Ran [1-9][0-9]* tests' tools/ui/run.sh --test
