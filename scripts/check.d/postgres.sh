# shellcheck shell=bash
# Shared by the steps that test against a real Postgres 16. GitHub's machine brings only a newer one. Nobody's own computer gets
# packages from a test: there, a missing Postgres 16 makes the tests red.
if [ -n "${GITHUB_ACTIONS:-}" ] && [ ! -x /usr/lib/postgresql/16/bin/initdb ]; then bash server/install-postgres.sh; fi
