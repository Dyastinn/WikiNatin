#!/usr/bin/env bash
# Puts a backup of backup.sh back:
#   ./scripts/restore.sh backups/wikinatin-2026-12-22-180000.tar
# With --replace after it, also when there is already a wiki here. That one is then gone, so back it up first.
set -euo pipefail

if [ $# -lt 1 ] || [ ! -f "$1" ]; then
    echo "Use: ./scripts/restore.sh <backup file> [--replace]" >&2
    exit 1
fi

backup=$(realpath "$1")
replace=${2:-}
cd "$(dirname "$0")/.."

work=$(mktemp -d)
trap 'code=$?; rm -rf "$work"; [ $code -eq 0 ] || echo "Not restored." >&2' EXIT
tar -C "$work" -xf "$backup" database.dump files.tar

sql() { docker compose exec -T db psql -U wikinatin -v ON_ERROR_STOP=1 -qAt "$@"; }

docker compose up -d --wait db
has_users=$(sql -d wikinatin -c "SELECT to_regclass('public.users') IS NOT NULL")
if [ "$has_users" = t ] && [ "$(sql -d wikinatin -c 'SELECT count(*) FROM users')" != 0 ] && [ "$replace" != --replace ]; then
    echo "There is already a wiki here. To replace all of it, add --replace." >&2
    exit 1
fi

# Next to the old database, so that one is still there when something goes wrong.
sql -d postgres -c 'DROP DATABASE IF EXISTS wikinatin_restore' -c 'CREATE DATABASE wikinatin_restore'
docker compose exec -T db pg_restore -U wikinatin -d wikinatin_restore --exit-on-error < "$work/database.dump"

docker compose stop app
docker compose run --rm -T --no-deps --entrypoint tar app -C /data/files -x < "$work/files.tar"
sql -d postgres -c 'DROP DATABASE wikinatin WITH (FORCE)' -c 'ALTER DATABASE wikinatin_restore RENAME TO wikinatin'

# An older backup is updated while the app starts.
docker compose up -d --wait
echo "Restored $backup"
