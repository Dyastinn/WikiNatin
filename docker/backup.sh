#!/usr/bin/env bash
# Backs up and restores the database and the uploaded files. Runs in a container, so it works on every system:
#   docker compose run --rm backup now
#   docker compose run --rm backup restore <file in the backups folder> [--replace]
# With "daily" it keeps running and makes a backup each day. More in docs/install.md.
set -euo pipefail

export PGHOST=db PGUSER=wikinatin
export PGPASSFILE=/tmp/pgpass
install -m 600 /password/pgpass "$PGPASSFILE" # pg_dump refuses one that others can read.

files=/data/files
folder=/backups
failed=/tmp/failed # The health check of the container looks at this.

sql() { psql -v ON_ERROR_STOP=1 -qAt "$@"; }
backups() { find "$folder" -maxdepth 1 -type f -name 'wikinatin-????-??-??-??????.tar' "$@"; }

back_up() (
    umask 077 # Only for the owner: it has all pages, and the hashed passwords.
    work=$(mktemp -d "$folder/.unfinished-XXXXXX")
    trap 'code=$?; rm -rf "$work"; [ $code -eq 0 ] || echo "The backup FAILED. Nothing was saved." >&2' EXIT

    # The database first: a file is on disk before the database knows it, so every file it knows is there.
    pg_dump -d wikinatin --format=custom > "$work/database.dump"
    pg_restore --list "$work/database.dump" > /dev/null

    # 1 means that a file was added or deleted meanwhile, which is fine.
    tar -C "$files" --numeric-owner -cf "$work/files.tar" . || [ $? -eq 1 ]
    tar -tf "$work/files.tar" > /dev/null

    name="wikinatin-$(date +%Y-%m-%d-%H%M%S).tar"
    tar -C "$work" -cf "$work/$name" database.dump files.tar
    # For whoever owns the folder, not root. Not every disk can do this.
    chown --reference="$folder" "$work/$name" 2> /dev/null || true
    mv "$work/$name" "$folder/$name"
    backups -mtime "+${KEEP_DAYS:-14}" -delete
    echo "Saved $name in the backups folder ($(du -h "$folder/$name" | cut -f1))"
)

# Looks at the newest backup instead of the clock, so a computer that was off at night catches up.
daily() {
    # What a stopped backup left behind.
    find "$folder" -maxdepth 1 -type d -name '.unfinished-*' -mmin +1440 -exec rm -rf {} +
    if [ "${DAILY_BACKUP:-off}" = off ]; then
        echo "Daily backups are off. Nothing is saved by itself. DAILY_BACKUP=on in .env turns them on."
        exec sleep infinity # Stopping would only make Docker start it again.
    fi
    while true; do
        if [ -z "$(backups -mmin -1440)" ]; then
            # In a process of its own, because "set -e" does nothing inside an "if".
            if bash "$0" now; then rm -f "$failed"; else touch "$failed"; fi
        fi
        sleep 600
    done
}

restore() {
    local name backup work has_users
    name=$(basename "${1:-}")
    backup=$folder/$name
    if [ -z "$name" ] || [ ! -f "$backup" ]; then
        echo "Use: docker compose run --rm backup restore <file> [--replace]"
        echo "The file has to be in the backups folder. These are there:"
        backups -printf '  %f\n' | sort
        exit 1
    fi >&2

    # It would keep working with the old database, and save files in between.
    if (exec 3<> /dev/tcp/app/8080) 2> /dev/null; then
        echo "The wiki is running. Stop it first: docker compose stop app" >&2
        exit 1
    fi

    work=$(mktemp -d)
    # shellcheck disable=SC2064
    trap "code=\$?; rm -rf '$work'; [ \$code -eq 0 ] || echo 'Not restored.' >&2" EXIT
    tar -C "$work" -xf "$backup" database.dump files.tar
    tar -tf "$work/files.tar" > /dev/null

    has_users=$(sql -d wikinatin -c "SELECT to_regclass('public.users') IS NOT NULL")
    if [ "$has_users" = t ] && [ "$(sql -d wikinatin -c 'SELECT count(*) FROM users')" != 0 ] && [ "${2:-}" != --replace ]; then
        echo "There is already a wiki here. To replace all of it, add --replace." >&2
        exit 1
    fi

    # Next to the old database, so that one is still there when something goes wrong.
    sql -d postgres -c 'DROP DATABASE IF EXISTS wikinatin_restore' -c 'CREATE DATABASE wikinatin_restore'
    pg_restore -d wikinatin_restore --exit-on-error "$work/database.dump"

    chown 1654:1654 "$files" 2> /dev/null || true # The user of the app, also when the volume is new.
    tar -C "$files" --numeric-owner -xf "$work/files.tar"
    sql -d postgres -c 'DROP DATABASE wikinatin WITH (FORCE)' -c 'ALTER DATABASE wikinatin_restore RENAME TO wikinatin'
    echo "Restored $name. Now start the wiki: docker compose up -d --build --wait"
}

case "${1:-}" in
    now) back_up ;;
    daily) daily ;;
    restore) restore "${@:2}" ;;
    *) sed -n '3,4s/^# *//p' "$0" >&2; exit 1 ;;
esac
