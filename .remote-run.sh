set -uo pipefail
dotnet test client/Dotnet/Tests --filter 'FullyQualifiedName~ThingsTests|FullyQualifiedName~ItemPictureTests' 2>&1 | grep -vE "warning|^\s*$" | tail -12
echo "=== PLANTED: the app shows the prism for a shard"
sed -i 's/Begins(id, "small_") => "gem_small"/Begins(id, "small_") => "gem_medium"/; s/Begins(id, "medium_") => "gem_medium"/Begins(id, "medium_") => "gem_small"/' client/Assets/Game/Menu/Logic/Things.cs
dotnet test client/Dotnet/Tests --filter 'FullyQualifiedName~ThingsTests' 2>&1 | grep -E "Failed|Passed|is drawn as|But was" | cut -c1-420 | head
true
