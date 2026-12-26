#!/usr/bin/env bash
# Installs Postgres 16 on GitHub's machine, which brings only a newer one. From the makers' own package source, signed.
# Only scripts/check.d/postgres.sh runs this, and only on GitHub: nobody's own computer gets packages from a test.
set -euo pipefail
helper=/usr/share/postgresql-common/pgdg/apt.postgresql.org.sh
if [ ! -x "$helper" ]; then sudo apt-get update -q; sudo apt-get install -yq postgresql-common; fi
sudo "$helper" -y
echo "create_main_cluster = false" | sudo tee /etc/postgresql-common/createcluster.conf > /dev/null # we start our own
sudo apt-get install -yq --no-install-recommends postgresql-16
/usr/lib/postgresql/16/bin/postgres --version
