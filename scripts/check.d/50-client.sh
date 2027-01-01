#!/usr/bin/env bash
# The Unity project as far as it can be proved without Unity: packages, links to the shared code, plain C#, the project's rules.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^prepare: ok' bash client/ci/prepare.sh
# CHECK_PART is client-1 to client-4, client-6 or client-7, or anything else for all. client-4 is "in none of the others", so no test is left out.
first= second= third= sixth= seventh= rest=
# See the list of the slowest classes at the end of a run. Move a class when a part takes too long.
# HandOverListTests, LargeTextTests, PlacesTests and ShapeTests share the pages that they walk through: keep them in one part. A class that nobody names runs in client-4.
# Never a whole "Game.Client.Tests.": NUnit holds a filter against the name of the .dll too, so it would mean every test.
for class in LicenceTests PublicLogTests UnityTestsScriptTests; do # they wait for programs
  first+="|FullyQualifiedName~Game.Client.Tests.$class." rest+="&FullyQualifiedName!~Game.Client.Tests.$class."
done
for class in CameraPictures EffectsTests ImpactTests LightLimitsTests ScreenshotTests; do # they play whole fights
  second+="|FullyQualifiedName~Game.Impact.Tests.$class." rest+="&FullyQualifiedName!~Game.Impact.Tests.$class."
done
for class in AssemblyWallsTests HandOverListTests HandoverTests LargeTextTests PicturesTests PlacesTests ShapeTests UnityCodeTests UnityJobTests; do # every page once more, and the project's rules
  third+="|FullyQualifiedName~Game.Client.Tests.$class." rest+="&FullyQualifiedName!~Game.Client.Tests.$class."
done
for class in PlaceTests ShowcaseTests; do # whole fights too, beside the economy
  sixth+="|FullyQualifiedName~Game.Impact.Tests.$class." rest+="&FullyQualifiedName!~Game.Impact.Tests.$class."
done
third+="|FullyQualifiedName~Game.BattleOverlay.Tests." rest+="&FullyQualifiedName!~Game.BattleOverlay.Tests." # whole folders, so a new class there goes along
sixth+="|FullyQualifiedName~Game.BattleView.Tests." rest+="&FullyQualifiedName!~Game.BattleView.Tests."
for class in NoDeadEndTests; do # the whole first session at each of its taps (T-255), in the part that had the most time left
  seventh+="|FullyQualifiedName~Game.Client.Tests.$class." rest+="&FullyQualifiedName!~Game.Client.Tests.$class."
done
seventh+="|FullyQualifiedName~Game.Effects.Tests." rest+="&FullyQualifiedName!~Game.Effects.Tests." # the light of every Arts and every Skill (T-179)
case ${CHECK_PART:-all} in client-1) only=(--filter "${first:1}") ;; client-2) only=(--filter "${second:1}") ;; client-3) only=(--filter "${third:1}") ;; client-6) only=(--filter "${sixth:1}") ;; client-7) only=(--filter "${seventh:1}") ;; client-4) only=(--filter "${rest:1}") ;; *) only=() ;; esac
timed dotnet test client/Dotnet/Tests "${only[@]}"
