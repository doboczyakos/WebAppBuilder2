#!/usr/bin/env bash
set -euo pipefail

post() {
    curl --silent --show-error --fail --output /dev/null --json @- "http://api:8080$1"
}

login="\"UserName\": \"demo\", \"Password\": \"$DEMO_USER_PASSWORD\""

curl --silent --output /dev/null --retry 100 --retry-delay 3 --retry-all-errors http://api:8080

if ! post /Authenticate <<< "{ $login }" 2> /dev/null; then
    post /User/Register <<< "{ \"Name\": \"Demo\", $login }"
    post /Project/Create <<'EOF'
{
    "UserId": 1,
    "Name": "Demo",
    "RepositoryPath": "/data/repos/demo.git",
    "RepositoryUserName": "demo",
    "RepositoryUserEmail": "demo@example.com",
    "RepositoryUserPassword": "not used by a local repository",
    "ViewModelsFolder": "WebAppBuilder.AspNetCore.TestWeb/Models",
    "RulesFolder": "WebAppBuilder.AspNetCore.TestWeb/Rules",
    "ResourcesFile": "WebAppBuilder.AspNetCore.TestWeb/Resource.resx"
}
EOF
fi
