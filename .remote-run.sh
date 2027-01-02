set -uo pipefail
bash scripts/check.d/pictures.sh | tail -1
dotnet test client/Dotnet/Tests --filter 'FullyQualifiedName~ThingsTests|FullyQualifiedName~Equip|FullyQualifiedName~Town|FullyQualifiedName~BattleOverlay|FullyQualifiedName~FirstSession|FullyQualifiedName~FirstWeapon|FullyQualifiedName~HandOver|FullyQualifiedName~SummonScreens|FullyQualifiedName~Results|FullyQualifiedName~Units' 2>&1 | grep -vE "warning|^\s*$|->" | tail -70 | cut -c1-500
true
