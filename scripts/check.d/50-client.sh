#!/usr/bin/env bash
# The Unity project as far as it can be proved without Unity: packages, links to the shared code, plain C#, the project's rules.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^prepare: ok' bash client/ci/prepare.sh
ran 'Passed! .*Passed: +[1-9]' dotnet test client/Dotnet/Tests
