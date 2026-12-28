#!/usr/bin/env bash
# Installs Postgres 16 on GitHub's machine, which brings only a newer one. From the makers' own package source, signed.
# Only scripts/check.d/postgres.sh runs this, and only on GitHub: nobody's own computer gets packages from a test.
set -euo pipefail
# Every call says NEEDRESTART_SUSPEND: without it, Ubuntu looks for services of the machine to start again after each install (man needrestart).
key=/usr/share/postgresql-common/pgdg/apt.postgresql.org.gpg
if [ ! -e "$key" ]; then sudo NEEDRESTART_SUSPEND=1 apt-get update -q; sudo NEEDRESTART_SUSPEND=1 apt-get install -yq postgresql-common; fi
# What the makers' apt.postgresql.org.sh writes. It then asks every source of the machine for news, and once a slow one took 25 seconds.
sudo tee /etc/apt/sources.list.d/pgdg.sources > /dev/null << END
Types: deb
URIs: https://apt.postgresql.org/pub/repos/apt
Suites: $(. /etc/os-release; echo "$VERSION_CODENAME")-pgdg
Components: main
Signed-By: $key
END
echo "create_main_cluster = false" | sudo tee /etc/postgresql-common/createcluster.conf > /dev/null # we start our own
install() { sudo NEEDRESTART_SUSPEND=1 apt-get install -yq --no-install-recommends postgresql-16; }
only=(-o Dir::Etc::sourcelist=/etc/apt/sources.list.d/pgdg.sources -o Dir::Etc::sourceparts=- -o APT::Get::List-Cleanup=0)
if ! { sudo NEEDRESTART_SUSPEND=1 apt-get "${only[@]}" update -q && install; }; then
  echo "Postgres 16 needs more than its own source has: asking all of them"
  sudo NEEDRESTART_SUSPEND=1 apt-get update -q
  install
fi
/usr/lib/postgresql/16/bin/postgres --version
