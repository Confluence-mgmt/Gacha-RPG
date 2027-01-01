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
# look <words> <what ran asks for>: 1 when it is red. 3 when it could not run: its log says so in these words, and nobody is guilty for a lost connection.
look() {
  local could_not=$1 said code=0; shift
  said=$(ran "$@" 2>&1) || code=1
  echo "$said"
  if [ $code = 1 ] && grep -qE "$could_not" <<< "$said"; then code=3; fi
  return $code
}
client() {
  local said
  # It fetches from NuGet and builds. Only code that does not compile is the fault of the changes.
  if ! said=$(ran '^prepare: ok' bash client/ci/prepare.sh 2>&1); then
    echo "$said"
    if grep -qE 'error CS[0-9]+' <<< "$said"; then return 1; fi
    return 3
  fi
  echo "$said"
  ran 'Passed! .*Passed: +[1-9]' dotnet test client/Dotnet/Tests --filter "$tests"
}
look 'never said' '^rules: ok' python3 -I scripts/lint_project.py & lint=$!
look 'could not download' '^hygiene: ' python3 -I tools/hygiene/hygiene.py check & hygiene=$!
client & client=$!
code=0
for one in $lint $client $hygiene; do
  end=0; wait "$one" || end=$?
  if [ $end = 3 ] && [ $code = 0 ]; then code=3; elif [ $end != 0 ] && [ $end != 3 ]; then code=1; fi # something red is red, whatever else could not run
done
case $code in 0) echo "early: PASSED ($SECONDS s)" ;; 3) echo "early: COULD NOT RUN ($SECONDS s), see above" ;; *) echo "early: FAILED ($SECONDS s)" ;; esac
exit $code
