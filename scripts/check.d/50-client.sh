#!/usr/bin/env bash
# The Unity project as far as it can be proved without Unity: packages, links to the shared code, plain C#, the project's rules.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^prepare: ok' bash client/ci/prepare.sh
# CHECK_PART is client-1, client-2 or anything else for all. The second part is "not in the first", so no test is in neither.
first= second=
for class in LicenceTests PublicLogTests UnityTestsScriptTests; do # about half of the time: they wait for programs. Move one when a part takes too long
  first+="|FullyQualifiedName~Game.Client.Tests.$class." second+="&FullyQualifiedName!~Game.Client.Tests.$class."
done
case ${CHECK_PART:-all} in client-1) only=(--filter "${first:1}") ;; client-2) only=(--filter "${second:1}") ;; *) only=() ;; esac
ran 'Passed! .*Passed: +[1-9]' dotnet test client/Dotnet/Tests "${only[@]}"
