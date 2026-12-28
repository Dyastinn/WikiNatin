# Install WikiNatin on Ubuntu without Docker

For an Ubuntu server where Docker isn't allowed or wanted. **With Docker it is less work**, because HTTPS, backups and the database are ready-made there: see [install.md](install.md).

Without Docker, some things are your own job: HTTPS, keeping Ubuntu up to date, and turning on backups.

1. [What you need](#1-what-you-need)
2. [Install .NET and Postgres](#2-install-net-and-postgres)
3. [Make the user and the database](#3-make-the-user-and-the-database)
4. [Install WikiNatin](#4-install-wikinatin)
5. [Create the Admin](#5-create-the-admin)
6. [HTTPS](#6-https)
7. [Other settings](#7-other-settings)
8. [Backups](#8-backups)
9. [Upgrade](#9-upgrade)
10. [When something is wrong](#10-when-something-is-wrong)

## 1. What you need

- **Ubuntu Server 24.04 or 26.04**, on Intel, AMD or ARM, and an account that can use `sudo`.
- 2 GB of memory and 10 GB of free disk space, plus room for uploads and backups.
- For a team, a name that leads to the server, such as `wiki.example.com`.

Another Linux with systemd, ASP.NET Core 10 and Postgres 16 or newer should work too, but we don't test it. For Windows, see [install-on-windows.md](install-on-windows.md).

## 2. Install .NET and Postgres

Both come from Ubuntu, so they get their security fixes together with the rest of the server.

```bash
sudo apt-get update
sudo apt-get install -y aspnetcore-runtime-10.0 postgresql curl
```

## 3. Make the user and the database

WikiNatin runs as its own Linux user, who can't sign in. Postgres lets that user in without a password, so there is none to keep.

```bash
sudo useradd --system --home-dir /var/lib/wikinatin --shell /usr/sbin/nologin wikinatin
sudo -u postgres createuser --createdb wikinatin
sudo -u postgres createdb --owner=wikinatin --template=template0 --encoding=UTF8 --locale=C.UTF-8 --locale-provider=icu --icu-locale=en-US wikinatin
```

## 4. Install WikiNatin

```bash
curl -fLO https://github.com/Dyastinn/WikiNatin/releases/latest/download/wikinatin-linux.tar.gz
sudo tar -C /opt -xzf wikinatin-linux.tar.gz
sudo install -m 600 /opt/wikinatin/linux/wikinatin.env /etc/wikinatin.env
sudo ln -s /opt/wikinatin/linux/wikinatin /usr/local/bin/wikinatin
sudo cp /opt/wikinatin/linux/wikinatin.service /opt/wikinatin/linux/wikinatin-backup.service /opt/wikinatin/linux/wikinatin-backup.timer /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now wikinatin
```

It starts again by itself after a reboot. The app is in `/opt/wikinatin`, your settings are in `/etc/wikinatin.env`, and the uploads are in `/var/lib/wikinatin`.

## 5. Create the Admin

For now, only the server itself can open the wiki. On your own computer, run `ssh -L 8090:localhost:8090 you@server`, keep it open, and open <http://localhost:8090>.

It asks for a name, email and password. That account becomes Admin. **Do this before step 6: whoever opens it first becomes Admin.**

## 6. HTTPS

Without HTTPS, others on the network can read passwords and pages. A proxy in front of WikiNatin takes care of it. This is with [Caddy](https://caddyserver.com), which gets and renews the certificate by itself:

```bash
sudo apt-get install -y caddy
```

Replace everything in `/etc/caddy/Caddyfile` with this, with your own name:

```
wiki.example.com {
	reverse_proxy 127.0.0.1:8090
}
```

- **The internet can reach the server** on ports 80 and 443: there is nothing more to set.
- **Only your own network can reach it:** add the line `tls internal` above `reverse_proxy`. Browsers warn until each computer trusts Caddy's [root certificate](install.md#only-your-own-network-can-reach-it), which is in `/var/lib/caddy/.local/share/caddy/pki/authorities/local/root.crt`.
- **Your company has a certificate:** add `tls /etc/caddy/cert.pem /etc/caddy/key.pem` there, and let the user `caddy` read both files.

Then add the address to `/etc/wikinatin.env`:

```
PublicAddress=https://wiki.example.com
```

```bash
sudo systemctl restart wikinatin caddy
```

Open your address and sign in. From now on, signing in works only through that address. For nginx, use the [example for Docker](install.md#start-it).

## 7. Other settings

All of them are in `/etc/wikinatin.env`, with what they do. After a change, run `sudo systemctl restart wikinatin`.

They have other names than in `.env` of the Docker install. Some messages of the app use the Docker names:

| Without Docker | With Docker |
| --- | --- |
| `PublicAddress` | `PUBLIC_ADDRESS` |
| `Files__MaxMegabytes` | `MAX_FILE_MEGABYTES` |
| `Files__ScannerAddress` | `CLAMAV_ADDRESS` |
| `Mail__Host`, `Mail__Port`, `Mail__User`, `Mail__Password` | `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD` |
| `Mail__From`, `Mail__Security` | `MAIL_FROM`, `SMTP_SECURITY` |
| `CompanyLogin__Name`, `CompanyLogin__Authority`, `CompanyLogin__ClientId`, `CompanyLogin__ClientSecret` | `OIDC_NAME`, `OIDC_AUTHORITY`, `OIDC_CLIENT_ID`, `OIDC_CLIENT_SECRET` |

What to fill in for [email](install.md#7-email) is the same. To test it: `sudo wikinatin test-email you@example.com`. Signing in with a company account is in [company-login.md](company-login.md).

## 8. Backups

**Daily backups are off until you turn them on.** Without them, a broken disk or a mistake can cost you the whole wiki. Unless something else already backs up the server:

```bash
sudo systemctl enable --now wikinatin-backup.timer
```

Each backup is a file in `/var/lib/wikinatin/backups` with everything: the database and the uploaded files. After 14 days it is deleted. **Copy that folder to another machine.** To choose another folder or number of days, see `/etc/wikinatin.env`.

To make one now, also with daily backups off:

```bash
sudo wikinatin backup
```

`systemctl status wikinatin-backup` says whether the last one worked. Look at it now and then. A backup holds every page and the hashed passwords, so keep it as safe as the wiki. It doesn't hold `/etc/wikinatin.env`.

### Restore

On a new server, do steps 2 to 4, and put the backup in `/var/lib/wikinatin/backups`, readable for the user `wikinatin`. Then:

```
sudo systemctl stop wikinatin
sudo wikinatin restore wikinatin-2026-12-22-180000.tar
sudo systemctl start wikinatin
```

When there is already a wiki, add `--replace`. What was added after the backup is then gone.

A backup made with Docker or on Windows works here, and the other way around, unless its Postgres is newer than yours. The Docker install and Ubuntu 26.04 have Postgres 18, and Ubuntu 24.04 has 16.

## 9. Upgrade

Read [CHANGELOG.md](../CHANGELOG.md) first. Then:

```bash
sudo wikinatin backup
curl -fLO https://github.com/Dyastinn/WikiNatin/releases/latest/download/wikinatin-linux.tar.gz
sudo systemctl stop wikinatin
sudo rm -rf /opt/wikinatin
sudo tar -C /opt -xzf wikinatin-linux.tar.gz
sudo cp /opt/wikinatin/linux/wikinatin.service /opt/wikinatin/linux/wikinatin-backup.service /opt/wikinatin/linux/wikinatin-backup.timer /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl start wikinatin
```

Pages, files, accounts and `/etc/wikinatin.env` stay, and the database is updated while it starts.

After Ubuntu updates .NET, run `sudo systemctl restart wikinatin`, unless Ubuntu did it itself. Until then it still runs the old one.

## 10. When something is wrong

| What you see | What to do |
| --- | --- |
| An error number, or it doesn't start | `sudo journalctl -u wikinatin`, and look for that number |
| "The database is not ready" | `sudo journalctl -u wikinatin` says why, and `pg_lsclusters` whether Postgres is online |
| "Peer authentication failed" | The Linux user and the user in Postgres must both be `wikinatin` ([step 3](#3-make-the-user-and-the-database)) |
| Signing in brings you back to the sign-in page | You use another address than `PublicAddress`, or `http://` |
| 502 from Caddy | `systemctl status wikinatin` shows whether it runs |
| Port 8090 is in use | Change it in `/etc/wikinatin.env` and in the Caddyfile |
| An Admin forgot their password | `sudo wikinatin reset-password ana@example.com` gives a temporary one |

To report a bug, open an [issue](https://github.com/Dyastinn/WikiNatin/issues) with the version from Settings, About. Leave out names, addresses and page text.
