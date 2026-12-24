#!/usr/bin/env bash
# Saves the database and the uploaded files in one file with the date in its name:
#   ./scripts/backup.sh [folder]
# Without a folder, in "backups" next to compose.yaml. Deletes backups there that are older than KEEP_DAYS (14).
# WikiNatin keeps running. Restore with restore.sh. More in docs/install.md.
set -euo pipefail
cd "$(dirname "$0")/.."

folder=${1:-backups}
keep_days=${KEEP_DAYS:-14}

umask 077 # Only for whoever runs this: it has all pages, and the hashed passwords.
mkdir -p "$folder"
work=$(mktemp -d "$folder/.unfinished-XXXXXX")
trap 'code=$?; rm -rf "$work"; [ $code -eq 0 ] || echo "The backup FAILED. Nothing was saved." >&2' EXIT

# The database first: a file is on disk before the database knows it, so every file it knows is there.
docker compose exec -T db pg_dump -U wikinatin -d wikinatin --format=custom > "$work/database.dump"
docker compose exec -T db pg_restore --list < "$work/database.dump" > /dev/null

# 1 means that a file was added or deleted meanwhile, which is fine.
docker compose run --rm -T --no-deps --entrypoint tar app -C /data/files -c . > "$work/files.tar" || [ $? -eq 1 ]
tar -tf "$work/files.tar" > /dev/null

name="wikinatin-$(date +%Y-%m-%d-%H%M%S).tar"
tar -C "$work" -cf "$work/$name" database.dump files.tar
mv "$work/$name" "$folder/$name"
find "$folder" -maxdepth 1 -type f -name 'wikinatin-????-??-??-??????.tar' -mtime "+$keep_days" -delete
echo "Saved $folder/$name ($(du -h "$folder/$name" | cut -f1))"
