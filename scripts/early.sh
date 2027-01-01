#!/usr/bin/env bash
# The early look (T-268): what most often turns red when changes are joined, in under three minutes on this machine. The long check costs 20 machines 10 minutes.
#   scripts/early.sh        looks at the folder that this file is in. scripts/merge-group.sh runs it in a fresh copy of the joined files
# It proves nothing that the long check would leave out then: everything here runs there again.
# Exit: 0 green, 1 red, with the name of the test, 3 it could not run.
set -euo pipefail
cd "$(dirname "$0")/.."
bash scripts/setup.sh || { echo "early: the tools did not come"; exit 3; }
. scripts/check.d/lib.sh
# Each assembly by itself, metas, the rules of NUnit, and the jobs of Unity: each of these has been red in a train whose changes were all green alone.
tests='FullyQualifiedName~Game.Client.Tests.UnityJobTests.|FullyQualifiedName~Game.Client.Tests.AssemblyWallsTests.EachAssemblyUsesOnlyWhatItMay'
tests+='|FullyQualifiedName~Game.Client.Tests.AssertTests.NoTestGoesAroundIt|FullyQualifiedName~Game.Client.Tests.ProjectRulesTests.MetaFilesComplete'
ran '^rules: ok' python3 -I scripts/lint_project.py & lint=$!
ran '^hygiene: ' python3 -I tools/hygiene/hygiene.py check & hygiene=$!
(ran '^prepare: ok' bash client/ci/prepare.sh && ran 'Passed! .*Passed: +[1-9]' dotnet test client/Dotnet/Tests --filter "$tests") & client=$!
code=0
for one in $lint $client $hygiene; do wait "$one" || code=1; done
[ $code = 0 ] && echo "early: PASSED ($SECONDS s)" || echo "early: FAILED ($SECONDS s)"
exit $code
