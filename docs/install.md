# Install WikiNatin

From an empty Linux server to a running wiki with HTTPS and daily backups. It takes about half an hour.

1. [What you need](#1-what-you-need)
2. [Get WikiNatin](#2-get-wikinatin)
3. [Start it and create the Admin](#3-start-it-and-create-the-admin)
4. [HTTPS](#4-https)
5. [Backups](#5-backups)
6. [Upgrade](#6-upgrade)
7. [When something is wrong](#7-when-something-is-wrong)

Only trying it out on your own computer? Do steps 1 to 3 and stop there.

## 1. What you need

- A Linux server with 2 GB of memory and 10 GB of free disk space, plus room for uploads and backups. The first start builds the app and needs the internet.
- [Docker Engine](https://docs.docker.com/engine/install/) with the Compose plugin. `docker compose version` has to answer.
- Git.
- A name for the wiki that leads to the server, such as `wiki.example.com`. Ask whoever manages your DNS.

Use a user that may run `docker`, not root.

## 2. Get WikiNatin

```bash
git clone https://github.com/Dyastinn/WikiNatin.git
cd WikiNatin
cp .env.example .env
chmod 600 .env
```

Give the database a random password. Do this before the first start, because the database keeps the first password it gets:

```bash
sed -i "s/^POSTGRES_PASSWORD=.*/POSTGRES_PASSWORD=$(openssl rand -hex 24)/" .env
```

On a server, let only the server itself reach the app for now. Open `.env` and set:

```
WIKINATIN_PORT=127.0.0.1:8090
```

The other settings are explained in `.env`. If you want the uploads in a folder of your own, set `FILES_FOLDER` now.

## 3. Start it and create the Admin

```bash
docker compose up -d --build --wait
```

The first time takes a few minutes. It ends with both containers "Healthy", and they start again by themselves after a reboot.

- **On your own computer:** open <http://localhost:8090>.
- **On a server:** do step 4 first, then open your address.

It asks for a name, email and password. That account becomes Admin. **Do this right away: whoever opens it first becomes Admin.**

To do it before anyone else can reach the server, connect from your computer with `ssh -L 8090:localhost:8090 you@server`, and open <http://localhost:8090> there. Do this before you set `PUBLIC_ADDRESS`.

## 4. HTTPS

Without HTTPS, others on the network can read passwords and pages. A small program in front of WikiNatin, a reverse proxy, takes care of it. This guide uses [Caddy](https://caddyserver.com/docs/install), because it gets and renews certificates by itself.

Install Caddy, then put this in `/etc/caddy/Caddyfile`, with your own name:

```
wiki.example.com {
    reverse_proxy 127.0.0.1:8090
}
```

- **The internet can reach the server** on ports 80 and 443: this is all.
- **Only your own network can reach it:** add the line `tls internal` above `reverse_proxy`. Caddy then makes its own certificate, and browsers warn about it until its root certificate is installed on each computer (`/var/lib/caddy/.local/share/caddy/pki/authorities/local/root.crt`). If your company has its own certificate for the name, use `tls /path/to/cert.pem /path/to/key.pem` instead.

Load it with `sudo systemctl reload caddy`.

Then tell WikiNatin its address, in `.env`:

```
PUBLIC_ADDRESS=https://wiki.example.com
```

```bash
docker compose up -d --wait
```

From now on it only works through that address. Open it, and sign in or create the Admin.

<details>
<summary>With nginx instead of Caddy</summary>

nginx refuses uploads above 1 MB by itself, so tell it to let WikiNatin decide. Keep the number a little above `MAX_FILE_MEGABYTES`.

```
server {
    listen 443 ssl;
    server_name wiki.example.com;
    ssl_certificate     /path/to/cert.pem;
    ssl_certificate_key /path/to/key.pem;
    client_max_body_size 101m;

    location / {
        proxy_pass http://127.0.0.1:8090;
    }
}
```

</details>

## 5. Backups

```bash
./backup.sh
```

This saves everything, the database and the uploaded files, in one file such as `backups/wikinatin-2026-12-22-180000.tar`. The wiki keeps running. Backups older than 14 days are deleted; set `KEEP_DAYS` for another number.

Run it every night, and copy the backups to another machine. A backup on the same disk is lost together with the wiki. Open the list of planned tasks with `crontab -e` and add, with your own folder and machine:

```
0 2 * * * cd /home/you/WikiNatin && ./backup.sh >> backups.log 2>&1 && rsync -a backups/ you@other-machine:wikinatin-backups/
```

For `rsync`, the server needs an SSH key that the other machine accepts. Look at `backups.log` now and then: a backup that failed says "The backup FAILED".

A backup holds every page and the hashed passwords, so keep it as safe as the wiki. It doesn't hold `.env`.

### Restore

On a new machine, do steps 1 and 2, but don't start it. Then:

```bash
./restore.sh /path/to/wikinatin-2026-12-22-180000.tar
```

It starts the wiki with everything as it was at that moment, and everyone keeps their password. A backup of an older version is updated while it starts. A backup of a newer version doesn't work, so upgrade first.

On a machine that already has a wiki, it refuses. To go back to a backup there, add `--replace`. What was added after the backup is then gone.

Try this once every few months on another computer. Only a backup you have restored is one you can trust.

## 6. Upgrade

Read [CHANGELOG.md](../CHANGELOG.md) first, then:

```bash
./backup.sh
git pull
docker compose up -d --build --wait
```

The database is updated while it starts. Pages, files and accounts stay, and nobody is signed out. The version is at the bottom of every page.

If the new version doesn't work for you, go back. The number of the old version was at the bottom of the page, such as `57078d7`:

```bash
git checkout 57078d7
docker compose build
./restore.sh backups/<the backup from before> --replace
```

`git checkout main` brings you back to the newest version later.

Don't change `pgvector/pgvector:pg18` in `compose.yaml` to a newer Postgres. It can't read the data of an older one.

## 7. When something is wrong

| What you see | What to do |
| --- | --- |
| An error number | `docker compose logs app`, and look for that number |
| "The database is not ready" | `docker compose ps` shows whether `db` is healthy, `docker compose logs db` says why not |
| `db` says "password authentication failed" | `POSTGRES_PASSWORD` was changed after the first start. Put the first one back in `.env` |
| Signing in brings you back to the sign-in page | You use another address than `PUBLIC_ADDRESS`, or `http://` |
| The app doesn't start and says "PUBLIC_ADDRESS must be like…" | It needs `https://` and only the name |
| The port is in use | Set another `WIKINATIN_PORT` in `.env`, and in the Caddyfile |
| An Admin forgot their password | `docker compose exec app dotnet WikiNatin.Web.dll reset-password ana@example.com` gives a temporary one |
| Uploads fail with your own `FILES_FOLDER` | The app must own it: `sudo chown -R 1654 /srv/wikinatin/files` |

To report a bug, open an [issue](https://github.com/Dyastinn/WikiNatin/issues) with the version from the bottom of the page. Leave out names, addresses and page text.
