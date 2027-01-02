#!/usr/bin/env bash
# The tools that make pictures and motion, side by side: each is one Python program that uses one processor or two, and GitHub's machine has four.
# Their run.sh makes a Python environment outside the project on the first run.
set -euo pipefail
. scripts/check.d/lib.sh
# Art jobs: law 7, law 8 and the money stop, all with a pretend provider. No key, no network once the packages are there.
ran 'Ran [1-9][0-9]* tests' env -u FAL_KEY -u FAL_BILLING_KEY tools/art/jobs/run.sh --test & jobs=$!
# T-027 and T-037: cut out, retime, check, pack.
ran '^Ran [1-9][0-9]* tests? in' bash tools/art/post/run.sh --test & post=$!
# T-155: same pictures twice, and the limits of R87 and R91 are measured.
ran '^Ran [1-9][0-9]* tests? in' bash tools/motion/run.sh --test & motion=$!
# T-171: the poses of the mannequin by numbers. Its one test that draws needs Blender and says loudly that it is left out.
ran '^Ran [1-9][0-9]* tests? in' bash tools/art/mannequin/run.sh --test & mannequin=$!
# T-277: the tool that buys sounds, with a pretend seller.
ran '^Ran [1-9][0-9]* tests? in' env -u FAL_KEY -u FAL_BILLING_KEY bash tools/sounds/trial/run.sh --test & sounds=$!
code=0
for one in $jobs $post $motion $mannequin $sounds; do wait "$one" || code=1; done
exit $code
