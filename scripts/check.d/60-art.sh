#!/usr/bin/env bash
# Art jobs: law 7, law 8 and the money stop, all with a pretend provider. No key, no network once the packages are there.
set -euo pipefail
. scripts/check.d/lib.sh
ran 'Ran [1-9][0-9]* tests' env -u FAL_KEY -u FAL_BILLING_KEY tools/art/jobs/run.sh --test
