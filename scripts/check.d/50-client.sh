#!/usr/bin/env bash
# The Unity project as far as it can be proved without Unity: packages, links to the shared code, plain C#, the project's rules.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^prepare: ok' bash client/ci/prepare.sh
# CHECK_PART is client-1 to client-3, or anything else for all. The last part is "in none of the others", so no test is left out.
first= second= rest=
# About a third of the time each, see the list of the slowest classes at the end of a run. Move a class when a part takes too long.
for class in LicenceTests PublicLogTests UnityTestsScriptTests; do # they wait for programs
  first+="|FullyQualifiedName~Game.Client.Tests.$class." rest+="&FullyQualifiedName!~Game.Client.Tests.$class."
done
for class in CameraPictures EffectsTests ImpactTests LightLimitsTests ScreenshotTests; do # they play whole fights
  second+="|FullyQualifiedName~Game.Impact.Tests.$class." rest+="&FullyQualifiedName!~Game.Impact.Tests.$class."
done
case ${CHECK_PART:-all} in client-1) only=(--filter "${first:1}") ;; client-2) only=(--filter "${second:1}") ;; client-3) only=(--filter "${rest:1}") ;; *) only=() ;; esac
timed dotnet test client/Dotnet/Tests "${only[@]}"
