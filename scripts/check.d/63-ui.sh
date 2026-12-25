#!/usr/bin/env bash
# Screen checks: first the proof that they catch each fault and nothing else, then every captured screen in the project.
set -euo pipefail
. scripts/check.d/lib.sh
ran 'Ran [1-9][0-9]* tests' tools/ui/run.sh --test
tools/ui/run.sh check --project
