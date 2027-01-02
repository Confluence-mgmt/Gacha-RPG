set -uo pipefail
T="dotnet test client/Dotnet/Tests --filter"
echo "== with the repair"; $T 'FullyQualifiedName~BattleView|FullyQualifiedName~FirstTouch|FullyQualifiedName~BattleOverlay.Tests.CardTests' 2>&1 | grep -E "Failed|Passed!|error|Expected|But was|missing" | head -40 | cut -c1-400
sed -i '/^            _stage.Draw();$/{x;s/^/x/;/^x$/{x;d};x}' client/Assets/Game/BattleView/BattleScreen.cs; git diff --stat; grep -n "_stage.Draw" client/Assets/Game/BattleView/BattleScreen.cs
echo "== without it"; $T 'FullyQualifiedName~TheStageIsDrawnBeforeTheCardGoes' 2>&1 | grep -E "Failed|Passed!|error|missing" | head | cut -c1-400
true
