set -uo pipefail
git lfs pull -I "client/Assets/Art/Units/u01/Resources/Showcase/**,client/Assets/Art/Units/u02/Resources/Showcase/**,client/Assets/Art/Places/**,client/Assets/Art/Enemies/**" 2>&1 | tail -2
dotnet test client/Dotnet/Tests --filter 'FullyQualifiedName~HeroCutInTests|FullyQualifiedName~ShowcaseTests' 2>&1 | grep -vE "warning|^\s*$" | tail -30
echo "=== PLANTED: larger, as the others are framed"
python3 - <<'P'
import json
p="client/Assets/Art/Units/u01/Resources/Showcase/u01/showcase.json"; b=json.load(open(p))
for s in ("true","super"): b[s]["near"]=2.2; b[s]["sign"]=b[s]["face"]
json.dump(b,open(p,"w"))
P
dotnet test client/Dotnet/Tests --filter Name~KaedasWholeSword 2>&1 | grep -vE "warning|^\s*$" | grep -E "Failed|Passed|lies at" | head -30
true
