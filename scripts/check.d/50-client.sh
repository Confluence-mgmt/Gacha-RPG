#!/usr/bin/env bash
# The Unity project as far as it can be proved without Unity: packages, links to the shared code, plain C#, the project's rules.
set -euo pipefail
. scripts/check.d/lib.sh
if [ "${CHECK_PART:-all}" = pictures ] || [ "${CHECK_PART:-all}" = all ]; then ran '^pictures: ok' bash scripts/check.d/pictures.sh; fi
ran '^prepare: ok' bash client/ci/prepare.sh
# CHECK_PART is client-1 to client-4, client-6 to client-12 or pictures, or anything else for all. client-4 is "in none of the others", so no test is left out.
first= second= third= sixth= seventh= eighth= ninth= tenth= eleventh= twelfth= pictures= rest=
# See the list of the slowest classes at the end of a run. Move a class when a part takes too long.
# HandOverListTests, LargeTextTests, PlacesTests and ShapeTests share the pages that they walk through: keep them in one part. A class that nobody names runs in client-4.
# Never a whole "Game.Client.Tests.": NUnit holds a filter against the name of the .dll too, so it would mean every test.
for class in HandoverTests LicenceTests PublicLogTests StageFlashTests UnityTestsScriptTests; do # they wait for programs, and the flashes are computed meanwhile
  first+="|FullyQualifiedName~Game.Client.Tests.$class." rest+="&FullyQualifiedName!~Game.Client.Tests.$class."
done
for class in CastingTests StagingTests; do # they look at the same fights: keep them in one part
  first+="|FullyQualifiedName~Game.Impact.Tests.$class." rest+="&FullyQualifiedName!~Game.Impact.Tests.$class."
done
for class in ImpactTests ScreenshotTests; do # they play whole fights
  second+="|FullyQualifiedName~Game.Impact.Tests.$class." rest+="&FullyQualifiedName!~Game.Impact.Tests.$class."
done
for class in AssemblyWallsTests HandOverListTests LargeTextTests PicturesTests PlacesTests ShapeTests UnityCodeTests UnityJobTests; do # every page once more, and the project's rules
  third+="|FullyQualifiedName~Game.Client.Tests.$class." rest+="&FullyQualifiedName!~Game.Client.Tests.$class."
done
for class in PlaceTests ShowcaseTests; do # whole fights too, beside the economy
  sixth+="|FullyQualifiedName~Game.Impact.Tests.$class." rest+="&FullyQualifiedName!~Game.Impact.Tests.$class."
done
third+="|FullyQualifiedName~Game.BattleOverlay.Tests." rest+="&FullyQualifiedName!~Game.BattleOverlay.Tests." # whole folders, so a new class there goes along
sixth+="|FullyQualifiedName~Game.BattleView.Tests." rest+="&FullyQualifiedName!~Game.BattleView.Tests."
# Fights run side by side on all processors. Walks through pages run one after the other, because the app keeps much once for a program: they fill a part fastest.
for class in Client.Tests.CleanLessonTests Client.Tests.NoDeadEndTests Impact.Tests.SwipeTests; do # NoDeadEndTests: the whole first session at each of its taps (T-255)
  eighth+="|FullyQualifiedName~Game.$class." rest+="&FullyQualifiedName!~Game.$class."
done
for class in DropInTests FirstFightsTests HeaviestBlowTests HeroPagesTests NeverBlackTests PhoneStorageTests UnityStateTests; do
  ninth+="|FullyQualifiedName~Game.Client.Tests.$class." rest+="&FullyQualifiedName!~Game.Client.Tests.$class."
done
for folder in ArenaScreens Audio Equip FirstSession MoneyShop PlayerNameScreen RaidScreens Results Resume RoomScreens SummonScreens; do
  ninth+="|FullyQualifiedName~Game.$folder.Tests." rest+="&FullyQualifiedName!~Game.$folder.Tests."
done
for class in Impact.Tests.ChainBeatTests Impact.Tests.HoldsTests Impact.Tests.SkyTests; do # a good half of what client-4 took when it came near the end of its 15 minutes, 2 January 2027
  tenth+="|FullyQualifiedName~Game.$class." rest+="&FullyQualifiedName!~Game.$class."
done
for class in ChainLengthTests CutInTests LastBattleTests TallGlassTests; do # whole fights, side by side: two thirds of what client-4 took when it was cut off at its 15 minutes, 2 January 2027 (T-264)
  eleventh+="|FullyQualifiedName~Game.Impact.Tests.$class." rest+="&FullyQualifiedName!~Game.Impact.Tests.$class."
done
for folder in FramePlayer.Tests Impact.Tests.VeilTests Motion.Tests; do # VeilTests reads no picture of Git LFS, only the numbers beside them
  twelfth+="|FullyQualifiedName~Game.$folder." rest+="&FullyQualifiedName!~Game.$folder."
done
for class in EffectsTests LightLimitsTests; do
  seventh+="|FullyQualifiedName~Game.Impact.Tests.$class." rest+="&FullyQualifiedName!~Game.Impact.Tests.$class."
done
seventh+="|FullyQualifiedName~Game.Effects.Tests." rest+="&FullyQualifiedName!~Game.Effects.Tests." # the light of every Arts and every Skill (T-179)
# Whoever looks at a picture of Git LFS runs in "pictures", the one part that has them (T-268): elsewhere such a test is skipped or sees nothing. scripts/tests/test_check_parts.py names who is missing.
for class in Client.Tests.FilledPagesTests Client.Tests.HeroRoomTests Client.Tests.LightPagesTests Client.Tests.SceneFitsTests Client.Tests.SpeakerTests Client.Tests.StagePictures Client.Tests.TeamStageTests Impact.Tests.BlackTests Impact.Tests.BorderTests Impact.Tests.CameraPictures Impact.Tests.ShowcaseFilm Impact.Tests.WholeTests Menu.Tests.BannerArtTests Menu.Tests.HeroArtTests UiKit.Tests.GalleryTests UiKit.Tests.KitTests UiKit.Tests.PaintedTests UiKit.Tests.PlateLight Units.Tests.TeamStripTests; do
  pictures+="|FullyQualifiedName~Game.$class." rest+="&FullyQualifiedName!~Game.$class."
done
case ${CHECK_PART:-all} in pictures) only=(--filter "${pictures:1}") ;; client-1) only=(--filter "${first:1}") ;; client-2) only=(--filter "${second:1}") ;; client-3) only=(--filter "${third:1}") ;; client-6) only=(--filter "${sixth:1}") ;; client-7) only=(--filter "${seventh:1}") ;; client-8) only=(--filter "${eighth:1}") ;; client-9) only=(--filter "${ninth:1}") ;; client-10) only=(--filter "${tenth:1}") ;; client-11) only=(--filter "${eleventh:1}") ;; client-12) only=(--filter "${twelfth:1}") ;; client-4) only=(--filter "${rest:1}") ;; *) only=() ;; esac
timed dotnet test client/Dotnet/Tests "${only[@]}"
