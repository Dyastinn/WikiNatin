#!/usr/bin/env bash
# Installs WikiNatin on a clean Ubuntu with the commands of docs/install-without-docker.md itself, so the guide can't go
# out of date. Docker is only the clean server here. Takes a few minutes.
#   tests/install-without-docker-test.sh [24.04 or 26.04]
set -euo pipefail

ubuntu=${1:-24.04}
repo=$(cd "$(dirname "$0")/.." && pwd)
work=$(mktemp -d)
server=wikinatin-test-server-$$
clean_up() {
    docker rm -fv "$server" > /dev/null 2>&1 || true
    docker rmi "$server" > /dev/null 2>&1 || true
    rm -rf "$work"
}
trap clean_up EXIT

fail() { echo "FAILED: $*" >&2; exit 1; }
step() { echo "== $*"; }
on() { docker exec -i -w /root "$server" bash -euo pipefail -c "$1"; }

# Runs every command in one step of the guide. It downloads the package that was made here, not the last release.
guide() {
    local commands
    commands=$(awk -v start="## $1. " '
        index($0, "## ") == 1 { inside = index($0, start) == 1 }
        inside && /^```bash$/ { code = 1; next }
        /^```$/ { code = 0 }
        inside && code' "$repo/docs/install-without-docker.md" |
        sed 's|https://github.com/[^ ]*/|file:///package/|; s|wikinatin upgrade$|wikinatin upgrade /package/wikinatin-linux.tar.gz|')
    [ -n "$commands" ] || fail "step $1 of the guide has no commands"
    on "$commands" < /dev/null > "$work/log" 2>&1 || { tail -n 40 "$work/log"; fail "step $1 of the guide"; }
}
wait_for_app() {
    on 'for _ in $(seq 60); do [ "$(curl -s -o /dev/null -w "%{http_code}" http://127.0.0.1:8090/health)" = 200 ] && exit; sleep 1; done; exit 1' \
        || { on 'journalctl -u wikinatin --no-pager | tail -n 40'; fail "$1"; }
}
shows() { grep "$1" > /dev/null; }
# In the server, with cookies. The certificate is Caddy's own.
browser() { docker exec -i "$server" curl -sSk --fail -L -b /root/cookies -c /root/cookies "$@"; }
send() { # address, then the fields
    local address=$1 token
    shift
    token=$(browser "$address" | grep -o '__RequestVerificationToken"[^>]* value="[^"]*' | head -n 1 | sed 's/.*value="//')
    browser "$address" --form-string "__RequestVerificationToken=$token" "$@" > "$work/answer.html"
}
sql() { on "sudo -u wikinatin psql -qAt wikinatin -c \"$1\""; }

step "Make the package"
"$repo/linux/package.sh" "$work" > "$work/log" 2>&1 || { tail -n 30 "$work/log"; fail "making the package"; }

step "Start a clean Ubuntu $ubuntu"
docker build -q -t "$server" - > /dev/null << END
FROM ubuntu:$ubuntu
RUN apt-get update && apt-get install -y systemd systemd-sysv dbus sudo && rm -f /usr/sbin/policy-rc.d
CMD ["/sbin/init"]
END
docker run -d --privileged --cgroupns=private --tmpfs /run --name "$server" -v "$work:/package:ro" "$server" > /dev/null
for _ in $(seq 30); do on 'systemctl is-system-running' 2> /dev/null | grep -qE 'running|degraded' && break; sleep 1; done

step "Install by the guide"
guide 2
guide 3
guide 4
wait_for_app "it does not start"
wiki=http://localhost:8090
send "$wiki/setup" --form-string "Form.Name=Ana" --form-string "Form.Email=ana@example.com" \
    --form-string "Form.Password=Correct-horse-9-battery" --form-string "Form.RepeatPassword=Correct-horse-9-battery"
[ "$(sql 'SELECT count(*) FROM users')" = 1 ] || { cat "$work/answer.html"; fail "creating the Admin"; }

step "Give it only the rights it needs"
[ "$(on 'ps -o user= -p "$(systemctl show -P MainPID wikinatin)"')" = wikinatin ] || fail "it doesn't run as its own user"
[ "$(on 'stat -c %a /etc/wikinatin.env')" = 600 ] || fail "others can read the settings"
if on 'curl -s --max-time 5 "http://$(hostname -I | cut -d " " -f 1):8090/health"'; then fail "it is open to other computers"; fi

step "Back up and restore"
guide 8
on 'systemctl is-active wikinatin-backup.timer' > /dev/null || fail "daily backups are not on"
backup=$(on 'ls /var/lib/wikinatin/backups' | tail -n 1)
[ "$(on "stat -c '%a %U' /var/lib/wikinatin/backups/$backup")" = "600 wikinatin" ] || fail "others can read the backup"
on 'install -D -o wikinatin -m 600 /dev/stdin /var/lib/wikinatin/files/later' <<< "added later"
sql "UPDATE users SET name = 'Someone else'"
if on "wikinatin restore $backup --replace" > "$work/log" 2>&1; then fail "it restored while the wiki was running"; fi
on 'systemctl stop wikinatin'
if on "wikinatin restore $backup" > "$work/log" 2>&1; then fail "it replaced a wiki without --replace"; fi
on "wikinatin restore $backup --replace" > "$work/log" 2>&1 || { cat "$work/log"; fail "restoring"; }
on 'systemctl start wikinatin'
wait_for_app "the restored wiki does not start"
[ "$(sql 'SELECT name FROM users')" = Ana ] || fail "the restored wiki is different"
[ "$(sql 'SELECT datlocprovider FROM pg_database WHERE datname = current_database()')" = i ] || fail "the restored wiki sorts in another way"
on "sed -i 's|^# BACKUP_FOLDER=.*|BACKUP_FOLDER=/mnt/missing|' /etc/wikinatin.env"
if on 'wikinatin backup' > "$work/log" 2>&1; then fail "it backs up to a folder that is missing"; fi
grep -q "does not exist: /mnt/missing" "$work/log" || { cat "$work/log"; fail "it does not say that the folder is missing"; }
on "sed -i '/^BACKUP_FOLDER=/d' /etc/wikinatin.env"

step "Upgrade by the guide"
if on 'wikinatin upgrade /etc/hosts' > "$work/log" 2>&1; then fail "it upgrades to a file that is something else"; fi
wait_for_app "a wrong file stopped the wiki"
on 'touch /opt/wikinatin/from-the-old-version'
backups=$(on 'ls /var/lib/wikinatin/backups | wc -l')
guide 9
if on 'ls -d /opt/wikinatin/from-the-old-version /opt/.wikinatin-upgrade-*' 2> /dev/null; then fail "the upgrade leaves old files"; fi
[ "$(on 'ls /var/lib/wikinatin/backups | wc -l')" -gt "$backups" ] || fail "the upgrade makes no backup"
[ "$(on 'stat -c "%a %U" /opt/wikinatin')" = "755 root" ] || fail "the upgrade gives the app other rights"
wait_for_app "it does not start after the upgrade"
browser "$wiki/" | shows "Ana" || fail "the upgrade signed the user out"

step "Reset a password"
on 'wikinatin reset-password ana@example.com' | shows "Temporary password" || fail "resetting a password"

step "HTTPS by the guide"
on "sed -i 's|^# PublicAddress=.*|PublicAddress=https://localhost|' /etc/wikinatin.env"
guide 6 # Installs Caddy. After filling in the file, again for the restart.
on 'printf "localhost {\n\ttls internal\n\treverse_proxy 127.0.0.1:8090\n}\n" > /etc/caddy/Caddyfile'
guide 6
wait_for_app "it does not start with HTTPS"
on 'for _ in $(seq 30); do curl -skf https://localhost/health > /dev/null && exit; sleep 1; done; exit 1' || fail "HTTPS does not answer"
browser https://localhost/ | shows 'type="password"' || fail "the sign-in page over HTTPS"

step "Start again after a reboot"
docker restart "$server" > /dev/null
wait_for_app "it does not start by itself"

echo "Everything works."
