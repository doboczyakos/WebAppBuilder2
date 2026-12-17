#!/usr/bin/env bash
set -euo pipefail

run() {
    git --no-pager show --format='=== %h %s'
    echo "=== dotnet run"
    setsid dotnet run --project WebAppBuilder.AspNetCore.TestWeb --no-launch-profile &
}

git config --global safe.directory '*'
[ -d .git ] || git clone --quiet /data/repos/demo.git .
git pull --quiet
dotnet build WebAppBuilder.AspNetCore.TestWeb
run

while sleep 3; do
    [ "$(git ls-remote origin HEAD | cut -f1)" = "$(git rev-parse HEAD)" ] && continue
    kill -- "-$!" 2> /dev/null || true
    wait "$!" || true
    git pull --quiet
    run
done
