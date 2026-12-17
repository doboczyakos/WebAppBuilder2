#!/usr/bin/env bash
set -euo pipefail

mkdir -p /data/certs /data/repos /data/work

if [ ! -f /data/certs/jwt.pfx ]; then
    openssl req -x509 -newkey rsa:2048 -nodes -days 3650 -subj /CN=WebAppBuilder -keyout /tmp/key.pem -out /tmp/cert.pem
    openssl pkcs12 -export -inkey /tmp/key.pem -in /tmp/cert.pem -passout pass: -out /data/certs/jwt.pfx
fi

if [ ! -d /data/repos/demo.git ]; then
    source="$(mktemp -d)"
    git clone https://github.com/doboczyakos/WebAppBuilderDemo.git "$source"
    cd "$source"
    git apply /tryout/demo-linux.patch
    git -c user.name=WebAppBuilder -c user.email=demo@example.com commit --all --message "Made the demo run on Linux"
    git clone --bare "$source" /data/repos/demo.git
fi

chown -R "$APP_UID" /data
