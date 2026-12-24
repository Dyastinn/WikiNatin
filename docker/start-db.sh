#!/usr/bin/env bash
# Starts Postgres, with a password nobody has to think of: at the first start it makes a random one.
# With POSTGRES_PASSWORD in .env, it uses that one. The other containers read it from /password/pgpass.
set -euo pipefail

if [ -z "${POSTGRES_PASSWORD:-}" ]; then
    [ -s /password/generated ] || (umask 077; od -An -N24 -tx1 /dev/urandom | tr -d ' \n' > /password/generated)
    POSTGRES_PASSWORD=$(cat /password/generated)
fi
export POSTGRES_PASSWORD

# A \ or : in the password needs a \ in front in this kind of file.
escaped=${POSTGRES_PASSWORD//\\/\\\\}
printf '*:*:*:wikinatin:%s\n' "${escaped//:/\\:}" > /password/pgpass
chmod 644 /password/pgpass # The app isn't root. Only the containers of WikiNatin have this volume.

exec docker-entrypoint.sh postgres
