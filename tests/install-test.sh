#!/usr/bin/env bash
# Tests with real containers what the other tests can't: installing, HTTPS, upgrading, backing up and restoring.
#   tests/install-test.sh [version to upgrade from]
# Without a version, it upgrades from the newest release (a tag such as v1.0.0), or skips that when there is none.
# It works in a temporary folder with its own containers, so an install on this computer isn't touched.
set -euo pipefail
cd "$(git -C "$(dirname "$0")" rev-parse --show-toplevel)"
repo=$PWD
from=${1:-$(git tag --list 'v*' --no-contains HEAD --sort=-v:refname | head -n 1)}

work=$(mktemp -d)
clean_up() {
    for name in one two wikinatin; do
        [ ! -f "$work/$name/compose.yaml" ] || (cd "$work/$name" && docker compose down -v --rmi local) > /dev/null 2>&1 || true
    done
    rm -rf "$work"
}
trap clean_up EXIT

fail() { echo "FAILED: $*" >&2; exit 1; }
step() { echo "== $*"; }

# The files as they are now, also when they aren't committed yet.
copy_current() { (cd "$repo" && git ls-files -co --exclude-standard -z | xargs -0 tar -c --ignore-failed-read 2> /dev/null) | tar -C "$1" -x; }

create_env() { # folder, port, port of the database
    printf 'COMPOSE_PROJECT_NAME=wikinatin-test-%s-%s\nWIKINATIN_PORT=%s\nPOSTGRES_PORT=%s\n' "$1" "$$" "$2" "$3" > "$work/$1/.env"
}
start() { (cd "$work/$1" && docker compose up -d --build --wait) > "$work/log" 2>&1 || { tail -n 30 "$work/log"; fail "$2"; }; }
backup() { (cd "$work/$1" && docker compose run --rm -T backup "${@:2}") > "$work/log" 2>&1; } # folder, then the command
stop_app() { (cd "$work/$1" && docker compose stop app) > /dev/null 2>&1; }

# Reads everything. "grep -q" stops at the first match, and then curl fails because nobody listens.
shows() { grep "$1" > /dev/null; }
browser() { curl -sS --fail -L -b "$work/cookies" -c "$work/cookies" "$@"; }
find_token() { grep -o '__RequestVerificationToken"[^>]* value="[^"]*' | head -n 1 | sed 's/.*value="//'; }
send() { # address, then the fields
    local address=$1 token
    shift
    token=$(browser "$address" | find_token)
    browser "$address" --form-string "__RequestVerificationToken=$token" "$@" > "$work/answer.html"
}

# How many rows each table has, and the checksum of each file.
describe() {
    (cd "$work/$1"
    docker compose exec -T db psql -U wikinatin -qAt -c "
        SELECT table_name, (xpath('/row/n/text()', query_to_xml('SELECT count(*) AS n FROM ' || quote_ident(table_name), false, true, '')))[1]
        FROM information_schema.tables WHERE table_schema = 'public' ORDER BY 1"
    docker compose exec -T app sh -c 'cd /data/files && find . -type f -exec sha256sum {} + | sort')
}

step "Install guide has only commands that every system has"
strange=$(awk '/^```bash$/ { inside = 1; next } /^```$/ { inside = 0 } inside && NF { print $1 }' README.md docs/install.md \
    | sort -u | grep -vxE 'git|cd|cp|curl|tar|docker|ssh|dotnet|tests/run.sh' || true)
[ -z "$strange" ] || fail "Windows or a Mac may not have: $strange"

mkdir "$work/one" "$work/two" "$work/backups"
create_env one 18090 15433
# One has its own password, with every character that is special somewhere. Two gets a random one.
printf "POSTGRES_PASSWORD='a:b\\\\c;d\"e\$f'\nDAILY_BACKUP=on\nBACKUP_FOLDER=%s\n" "$work/backups" >> "$work/one/.env"
create_env two 18091 15434
one=http://localhost:18090
two=http://localhost:18091

if [ -n "$from" ]; then
    step "Install $from"
    git archive "$from" | tar -C "$work/one" -x
else
    step "Install (no release yet, so no upgrade)"
    copy_current "$work/one"
fi
start one "it does not start"

send "$one/setup" --form-string "Form.Name=Ana" --form-string "Form.Email=ana@example.com" \
    --form-string "Form.Password=correct horse battery" --form-string "Form.RepeatPassword=correct horse battery"
send "$one/spaces/new" --form-string "Form.Name=Network"
echo "The plan" > "$work/plan.txt"
token=$(browser "$one/pages/new/1" | find_token)
browser "$one/files/add?space=1" --form-string "__RequestVerificationToken=$token" -F "Upload=@$work/plan.txt" > /dev/null
send "$one/pages/new/1" --form-string "Form.Title=Router" \
    --form-string "Form.Html=<p>Restart it with care</p>" --form-string "NewFileIds=1"
browser "$one/pages/1" | shows "Restart it with care" || fail "the page was not saved"
browser "$one/pages/1" | shows "plan.txt" || fail "the file is not an attachment"
[ "$(browser "$one/files/1")" = "The plan" ] || fail "the file was not saved"

if [ -n "$from" ]; then
    step "Upgrade to the current version"
    find "$work/one" -mindepth 1 -maxdepth 1 ! -name .env -exec rm -rf {} +
    copy_current "$work/one"
    start one "the upgrade does not start"
    browser "$one/pages/1" | shows "Restart it with care" || fail "the page is gone, or the user was signed out"
    [ "$(browser "$one/files/1")" = "The plan" ] || fail "the file is gone"
fi

step "Install from the package of a release"
"$repo/docker/package.sh" "wikinatin-test-one-$$-app" "$work"
tar -C "$work" -xzf "$work/wikinatin.tar.gz"
create_env wikinatin 18092 15435
(cd "$work/wikinatin" && docker compose up -d --wait) > "$work/log" 2>&1 || { tail -n 30 "$work/log"; fail "the package does not start"; }
curl -sSL --fail http://localhost:18092 | shows "Form.Name" || fail "the package does not show the setup"
backup wikinatin now || { cat "$work/log"; fail "backing up the package"; }
# An upgrade unpacks the new one over it.
tar -C "$work" -xzf "$work/wikinatin.tar.gz"
[ -f "$work/wikinatin/.env" ] && compgen -G "$work/wikinatin/backups/wikinatin-*.tar" > /dev/null || fail "unpacking again loses the settings or backups"
(cd "$work/wikinatin" && docker compose down -v) > /dev/null 2>&1

step "Back up"
for _ in $(seq 30); do compgen -G "$work/backups/wikinatin-*.tar" > /dev/null && break; sleep 1; done
compgen -G "$work/backups/wikinatin-*.tar" > /dev/null || fail "it makes no backup by itself"
rm "$work"/backups/wikinatin-*.tar
touch -d '30 days ago' "$work/backups/wikinatin-2020-01-01-000000.tar" "$work/backups/other.tar"
backup one now || { cat "$work/log"; fail "backing up"; }
backup=$(basename "$(ls "$work"/backups/wikinatin-"$(date -u +%Y)"-*.tar)")
[ "$(stat -c '%a %u' "$work/backups/$backup")" = "600 $(id -u)" ] || fail "others can read the backup, or the owner can't"
[ ! -e "$work/backups/wikinatin-2020-01-01-000000.tar" ] || fail "an old backup was kept"
[ -e "$work/backups/other.tar" ] || fail "a file that isn't a backup was deleted"

step "Restore on a clean machine"
copy_current "$work/two"
cp "$work/backups/$backup" "$work/two/backups/"
if backup two restore; then fail "it restores without a file"; fi
grep -q "  $backup" "$work/log" || { cat "$work/log"; fail "it does not list the backups"; }
backup two restore "$backup" || { tail -n 30 "$work/log"; fail "restoring"; }
start two "the restored wiki does not start"
describe one > "$work/one.txt"
describe two > "$work/two.txt"
grep -q '^page_revisions|1$' "$work/one.txt" && grep -q ' \./' "$work/one.txt" || fail "nothing to compare"
diff "$work/one.txt" "$work/two.txt" || fail "the restored wiki is different"
rm "$work/cookies"
send "$two/signin" --form-string "Form.Email=ana@example.com" --form-string "Form.Password=correct horse battery"
browser "$two/pages/1" | shows "Restart it with care" || fail "the restored page"
[ "$(browser "$two/files/1")" = "The plan" ] || fail "the restored file"
browser "$two/search?q=restrat" | shows "Router" || fail "searching in the restored wiki"
token=$(browser "$two/pages/new/1" | find_token)
browser "$two/files/add?space=1" --form-string "__RequestVerificationToken=$token" -F "Upload=@$work/plan.txt" > /dev/null || fail "uploading in the restored wiki"

step "Refuse to replace a wiki by accident"
if backup two restore "$backup" --replace; then fail "it was replaced while the wiki was running"; fi
grep -q "Stop it first" "$work/log" || { cat "$work/log"; fail "it does not say to stop the wiki"; }
send "$two/spaces/new" --form-string "Form.Name=Too much"
stop_app two
if backup two restore "$backup"; then fail "it was replaced"; fi
grep -q "add --replace" "$work/log" || { cat "$work/log"; fail "it does not say what to do"; }
backup two restore "$backup" --replace || { tail -n 30 "$work/log"; fail "replacing"; }
start two "the replaced wiki does not start"
describe two | grep -v ' \./' | diff <(grep -v ' \./' "$work/one.txt") - || fail "the replaced wiki is different"

step "Refuse a broken backup, and keep the wiki"
head -c 30000 "$work/backups/$backup" > "$work/two/backups/broken.tar"
stop_app two
if backup two restore broken.tar --replace; then fail "a broken backup was accepted"; fi
start two "the wiki does not start after a broken backup"
describe two | grep -v ' \./' | diff <(grep -v ' \./' "$work/one.txt") - || fail "a broken backup changed the wiki"

step "Turn on HTTPS"
printf 'COMPOSE_PROFILES=https\nPUBLIC_ADDRESS=https://wiki.example.com:18443\nHTTPS_CERTIFICATE=internal\nHTTP_PORT=18080\nHTTPS_PORT=18443\n' >> "$work/two/.env"
(cd "$work/two" && docker compose up -d --wait) > "$work/log" 2>&1 || { tail -n 30 "$work/log"; fail "it does not start with HTTPS"; }
(cd "$work/two" && docker compose cp https:/data/caddy/pki/authorities/local/root.crt "$work/root.crt") > /dev/null 2>&1
secure=https://wiki.example.com:18443
https_browser() { browser --noproxy '*' --cacert "$work/root.crt" --resolve wiki.example.com:18443:127.0.0.1 --resolve wiki.example.com:18080:127.0.0.1 "$@"; }
rm "$work/cookies"
token=$(https_browser "$secure/signin" | find_token)
https_browser "$secure/signin" --form-string "__RequestVerificationToken=$token" \
    --form-string "Form.Email=ana@example.com" --form-string "Form.Password=correct horse battery" > /dev/null
https_browser "$secure/pages/1" | shows "Restart it with care" || fail "signing in with HTTPS"
awk -F '\t' '$6 == "wikinatin-sign-in" && $4 == "TRUE" { found = 1 } END { exit !found }' "$work/cookies" || fail "the cookie is not only for HTTPS"
[ "$(https_browser -o /dev/null -w '%{url_effective}' "http://wiki.example.com:18080/")" = "$secure/" ] || fail "http:// does not go to https://"

step "Limit wrong passwords, also with a made-up address"
visitor() { # Someone else, who isn't signed in.
    curl -sS --noproxy '*' --cacert "$work/root.crt" --resolve wiki.example.com:18443:127.0.0.1 -b "$work/visitor" -c "$work/visitor" "$@"
}
token=$(visitor "$secure/signin" | find_token)
for try in $(seq 21); do
    answer=$(visitor -o /dev/null -w '%{http_code}' -H "X-Forwarded-For: 203.0.113.$try" --form-string "__RequestVerificationToken=$token" \
        --form-string "Form.Email=nobody@example.com" --form-string "Form.Password=wrong" "$secure/signin")
    [ "$try" != 20 ] || [ "$answer" = 200 ] || fail "wrong password $try gets $answer"
done
[ "$answer" = 429 ] || fail "wrong password 21 gets $answer"

step "Give each part only the rights it needs"
(cd "$work/two" && docker compose exec -T app sh -c '! touch /app/x 2> /dev/null && touch /tmp/x') || fail "the app can write in its own folder, or not in /tmp"
for part in app db backup https; do
    (cd "$work/two" && docker compose exec -T "$part" grep -Eq '^NoNewPrivs:[[:space:]]*1$' /proc/1/status) || fail "$part can get more rights"
done

step "Scan uploads for viruses"
sed -i 's/^COMPOSE_PROFILES=.*/COMPOSE_PROFILES=https,scan/' "$work/two/.env"
echo 'CLAMAV_ADDRESS=scan:3310' >> "$work/two/.env"
(cd "$work/two" && docker compose up -d --wait) > "$work/log" 2>&1 || { tail -n 30 "$work/log"; (cd "$work/two" && docker compose logs scan | tail -n 30); fail "it does not start with the virus scanner"; }
https_upload() { # file
    local token
    token=$(https_browser "$secure/pages/edit/1" | find_token)
    # A refused file is answered with 400 and the reason.
    https_browser "$secure/files/add?item=1" --no-fail --form-string "__RequestVerificationToken=$token" -F "Upload=@$1"
}
# The harmless test file that every virus scanner reports. In two parts, so this script isn't reported itself.
printf '%s%s' 'X5O!P%@AP[4\PZX54(P^)7CC)7}$EICAR-STANDARD-' 'ANTIVIRUS-TEST-FILE!$H+H*' > "$work/virus.txt"
https_upload "$work/virus.txt" | shows "found something harmful" || fail "a virus was not reported"
echo "Clean" > "$work/clean.txt"
https_upload "$work/clean.txt" | shows "clean.txt" || fail "a clean file was refused"
[ "$(cd "$work/two" && docker compose exec -T db psql -U wikinatin -qAt -c "SELECT count(*) FROM files WHERE name = 'virus.txt'")" = 0 ] || fail "a virus was added"
(cd "$work/two" && docker compose exec -T scan grep -Eq '^StreamMaxLength 100M' /etc/clamav/clamd.conf) || fail "the scanner has another size limit"

step "Read the email settings"
printf "SMTP_HOST=127.0.0.1\nSMTP_PORT=2525\nSMTP_USER=wiki\nSMTP_PASSWORD='a\$b'\nMAIL_FROM=wiki@example.com\n" >> "$work/two/.env"
(cd "$work/two" && docker compose up -d --wait) > "$work/log" 2>&1 || { tail -n 30 "$work/log"; fail "it does not start with email"; }
[ "$(cd "$work/two" && docker compose exec -T app printenv Mail__Password)" = 'a$b' ] || fail "the email password arrives changed"
# Nothing listens there, so it has to say that.
(cd "$work/two" && docker compose exec -T app dotnet WikiNatin.Web.dll test-email ana@example.com) > "$work/log" 2>&1 && fail "test-email says it worked"
grep -q "Could not send it" "$work/log" || { cat "$work/log"; fail "test-email does not say what is wrong"; }

step "Make no daily backups without the setting"
rm -f "$work"/two/backups/wikinatin-*.tar
start two "it does not start without daily backups"
sleep 5 # With them on, one is there by now.
(cd "$work/two" && docker compose logs backup) 2>&1 | shows "Daily backups are off" || fail "it does not say that they are off"
if compgen -G "$work/two/backups/wikinatin-*.tar" > /dev/null; then fail "it made a backup while they are off"; fi
backup two now || { cat "$work/log"; fail "making one yourself, with the daily ones off"; }
compgen -G "$work/two/backups/wikinatin-*.tar" > /dev/null || fail "the one you make yourself is missing"

step "Refuse a wrong certificate setting"
sed -i 's/^HTTPS_CERTIFICATE=.*/HTTPS_CERTIFICATE=wrong/' "$work/two/.env"
if (cd "$work/two" && docker compose up -d --wait) > "$work/log" 2>&1; then fail "it starts with a wrong certificate setting"; fi

step "Refuse a backup folder that is missing, such as on a disk that isn't connected"
if (cd "$work/one" && BACKUP_FOLDER="$work/missing" docker compose run --rm -T --no-deps backup now) > "$work/log" 2>&1; then fail "it backs up to a folder that is missing"; fi
grep -q "path does not exist" "$work/log" || { cat "$work/log"; fail "it does not say that the folder is missing"; }
[ ! -e "$work/missing" ] || fail "it made the missing folder"

step "Report a failed backup"
(cd "$work/one" && docker compose stop db) > /dev/null 2>&1
if (cd "$work/one" && docker compose run --rm -T --no-deps backup now) > "$work/log" 2>&1; then fail "it says a failed backup is fine"; fi
grep -q "The backup FAILED" "$work/log" || fail "it does not say that it failed"
[ "$(find "$work/backups" -mindepth 1 | wc -l)" = 2 ] || fail "it left an unfinished backup"
rm "$work/backups/$backup"
(cd "$work/one" && docker compose up -d --no-deps --force-recreate backup) > /dev/null 2>&1
# It takes a moment before it gives up on the database.
for _ in $(seq 60); do
    health=$(cd "$work/one" && docker compose ps --format '{{.Health}}' backup)
    [ "$health" != unhealthy ] || break
    sleep 1
done
[ "$health" = unhealthy ] || fail "the daily backup failed and looks healthy"

echo "Everything works."
