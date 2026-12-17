#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/tryout"

random() { od -An -N"$1" -tx1 /dev/urandom | tr -d ' \n'; }

if [ ! -f .env ]; then
    printf 'MSSQL_SA_PASSWORD=Aa1%s\nDEMO_USER_PASSWORD=%s\n' "$(random 16)" "$(random 4)" > .env
fi

docker compose up --build --detach

. ./.env
cat <<EOF

Designer  http://localhost:8080
          user: demo  password: $DEMO_USER_PASSWORD
Demo      http://localhost:8081

The demo application is rebuilt after each Save. Its output appears below.
Ctrl+C closes this log, the applications keep running.

EOF

docker compose logs --follow --tail 0 --no-log-prefix demo
