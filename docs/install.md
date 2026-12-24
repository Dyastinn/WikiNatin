# Install WikiNatin

From an empty Linux server to a running wiki with HTTPS and daily backups. It takes about half an hour.

1. [What you need](#1-what-you-need)
2. [Get WikiNatin](#2-get-wikinatin)
3. [Start it and create the Admin](#3-start-it-and-create-the-admin)
4. [HTTPS](#4-https)
5. [Change the address](#5-change-the-address)
6. [Virus scan](#6-virus-scan)
7. [Email](#7-email)
8. [Backups](#8-backups)
9. [Upgrade](#9-upgrade)
10. [When something is wrong](#10-when-something-is-wrong)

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

The other settings are explained in `.env`. If you want the uploads in a folder of your own, set `FILES_FOLDER` now.

## 3. Start it and create the Admin

```bash
docker compose up -d --build --wait
```

The first time takes a few minutes. It ends with both containers "Healthy", and they start again by themselves after a reboot.

For now, only the machine itself can open it:

- **On your own computer:** open <http://localhost:8090>.
- **On a server:** run `ssh -L 8090:localhost:8090 you@server` on your own computer, keep it open, and open <http://localhost:8090> there.

It asks for a name, email and password. That account becomes Admin. **Do this before step 4: whoever opens it first becomes Admin.**

To use another port than 8090, see [step 5](#5-change-the-address).

## 4. HTTPS

Without HTTPS, others on the network can read passwords and pages. WikiNatin comes with [Caddy](https://caddyserver.com), which takes care of it. Turn it on in `.env`, with your own name:

```
COMPOSE_PROFILES=https
PUBLIC_ADDRESS=https://wiki.example.com
```

Then choose where the certificate comes from.

### The internet can reach the server

This needs ports 80 and 443 open. There is nothing more to set: Caddy gets a certificate from Let's Encrypt and renews it.

### Only your own network can reach it

Caddy can make its own certificate. Add to `.env`:

```
HTTPS_CERTIFICATE=internal
```

The connection is then encrypted, but browsers warn until each computer trusts Caddy's root certificate. After starting, save it with:

```bash
docker compose cp https:/data/caddy/pki/authorities/local/root.crt wikinatin-root.crt
```

Install that file on each computer as a trusted root certificate. On Windows, open it and choose Install Certificate, Local Machine, "Trusted Root Certification Authorities". A company can do this for all computers at once with Group Policy.

### Your company has a certificate for the name

Put it in a folder `certs`, with these names. The first file also needs any certificates in between. If the folder is already there and refuses the files, put `sudo` in front.

```bash
mkdir -p certs
cp /path/to/cert.pem certs/cert.pem
cp /path/to/key.pem certs/key.pem
chmod 600 certs/key.pem
```

Add to `.env`:

```
HTTPS_CERTIFICATE=own
```

When you replace the files later, run `docker compose restart https`.

### Start it

```bash
docker compose up -d --wait
```

Open your address and sign in. From now on, signing in works only through that address. `http://` in front of it goes to `https://` by itself.

<details>
<summary>With your own nginx, Caddy or other proxy instead</summary>

Set only `PUBLIC_ADDRESS`, not `COMPOSE_PROFILES`, and let your proxy send everything to `http://127.0.0.1:8090`.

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

## 5. Change the address

You never have to: <http://localhost:8090> is fine for trying it out, and with HTTPS people use your own name. To change it anyway, change `.env` and run:

```bash
docker compose up -d --wait
```

Pages, files and accounts stay.

| What you want | In `.env` |
| --- | --- |
| Another port on this computer, such as <http://localhost:9000> | `WIKINATIN_PORT=127.0.0.1:9000` |
| Your own name, for everyone | [Step 4](#4-https) |
| Another name later | Change `PUBLIC_ADDRESS`. Everyone signs in again. An `own` certificate must be for the new name |
| Another port for HTTPS, when 80 or 443 is in use | `HTTP_PORT=8080`, `HTTPS_PORT=8443` and the same port in `PUBLIC_ADDRESS=https://wiki.example.com:8443` |
| Back to only <http://localhost:8090> | Remove `COMPOSE_PROFILES` and `PUBLIC_ADDRESS`, and also run `docker compose rm -sf https` |

- Keep `127.0.0.1:` in `WIKINATIN_PORT`. With only a number, everyone on the network can open it without HTTPS, also when a firewall such as `ufw` blocks the port, because Docker goes around it.
- With the `public` certificate, the internet must still reach the server on port 80 or 443, whatever `HTTP_PORT` and `HTTPS_PORT` say.

## 6. Virus scan

Optional. [ClamAV](https://www.clamav.net) can check every file and image before it is added. It needs 4 GB of memory next to the 2 GB of WikiNatin, because it keeps the whole list of known viruses in memory. Add to `.env`, with `https` only when you use it:

```
COMPOSE_PROFILES=https,scan
CLAMAV_ADDRESS=scan:3310
```

```bash
docker compose up -d --wait
```

The first start downloads it and takes some minutes. The list of viruses updates itself every day, for which the server needs the internet.

- When the scanner is off, nobody can upload. Files are never added without a check.
- Files that were already there are not checked.
- A scanner finds known viruses, not every harmful file.

To turn it off, take both out of `.env`, run `docker compose up -d --wait`, and then `docker compose rm -sf scan`.

## 7. Email

Optional. With email, someone who forgot their password gets a link to choose a new one. Without it, the sign-in page tells them to ask an Admin.

You need [HTTPS](#4-https) first, because the link has your `PUBLIC_ADDRESS` in it, and an account at a mail server or a mail service. Add to `.env`:

```
SMTP_HOST=smtp.example.com
SMTP_USER=wiki@example.com
SMTP_PASSWORD='your password'
MAIL_FROM=wiki@example.com
```

Then start it and send yourself a test. When it fails, the answer says why:

```bash
docker compose up -d --wait
docker compose exec app dotnet WikiNatin.Web.dll test-email you@example.com
```

- The port is 587. For another one, such as 465, add `SMTP_PORT=465`. The connection is always encrypted.
- A mail server in your own network that can't encrypt needs `SMTP_SECURITY=none`, without a password.
- Microsoft 365 turns signing in with a password off for this, unless its administrator allows "SMTP AUTH". Then use a service such as SendGrid.

### SendGrid

Make an API key that may only send mail, and verify the address of `MAIL_FROM` in SendGrid. The user name is really the word `apikey`:

```
SMTP_HOST=smtp.sendgrid.net
SMTP_USER=apikey
SMTP_PASSWORD='SG.your-api-key'
MAIL_FROM=wiki@example.com
```

Turn click tracking off in SendGrid, also for plain text emails. It would replace the link with one that goes through SendGrid.

## 8. Backups

```bash
./scripts/backup.sh
```

This saves everything, the database and the uploaded files, in one file such as `backups/wikinatin-2026-12-22-180000.tar`. The wiki keeps running. Backups older than 14 days are deleted; set `KEEP_DAYS` for another number.

Run it every night, and copy the backups to another machine. A backup on the same disk is lost together with the wiki. Open the list of planned tasks with `crontab -e` and add, with your own folder and machine:

```
0 2 * * * cd /home/you/WikiNatin && ./scripts/backup.sh >> backups.log 2>&1 && rsync -a backups/ you@other-machine:wikinatin-backups/
```

For `rsync`, the server needs an SSH key that the other machine accepts. Look at `backups.log` now and then: a backup that failed says "The backup FAILED".

A backup holds every page and the hashed passwords, so keep it as safe as the wiki. It doesn't hold `.env`.

### Restore

On a new machine, do steps 1 and 2, but don't start it. Then:

```bash
./scripts/restore.sh /path/to/wikinatin-2026-12-22-180000.tar
```

It starts the wiki with everything as it was at that moment, and everyone keeps their password. A backup of an older version is updated while it starts. A backup of a newer version doesn't work, so upgrade first.

On a machine that already has a wiki, it refuses. To go back to a backup there, add `--replace`. What was added after the backup is then gone.

Try this once every few months on another computer. Only a backup you have restored is one you can trust.

## 9. Upgrade

Read [CHANGELOG.md](../CHANGELOG.md) first, then:

```bash
./scripts/backup.sh
git pull
docker compose pull --ignore-buildable
docker compose up -d --build --wait
```

The `pull` line gets security fixes for Postgres and Caddy. The database is updated while it starts. Pages, files and accounts stay, and nobody is signed out. The version is in Settings, About.

If the new version doesn't work for you, go back. The number of the old version was in Settings, About, such as `57078d7`:

```bash
git checkout 57078d7
docker compose build
./scripts/restore.sh backups/<the backup from before> --replace
```

`git checkout main` brings you back to the newest version later.

Don't change `postgres:18-trixie` in `compose.yaml`. A newer Postgres can't read the data of an older one, and another system can sort words differently, which damages the search.

## 10. When something is wrong

| What you see | What to do |
| --- | --- |
| An error number | `docker compose logs app`, and look for that number |
| "The database is not ready" | `docker compose ps` shows whether `db` is healthy, `docker compose logs db` says why not |
| `db` says "password authentication failed" | `POSTGRES_PASSWORD` was changed after the first start. Put the first one back in `.env` |
| Signing in brings you back to the sign-in page | You use another address than `PUBLIC_ADDRESS`, or `http://`. To change it, see [step 5](#5-change-the-address) |
| The app doesn't start and says "PUBLIC_ADDRESS must be like…" | It needs `https://` and only the name |
| The port is in use | For 8090, 80 or 443, choose [another port](#5-change-the-address). For 5433, set `POSTGRES_PORT=5434` in `.env` |
| Other computers can't open `http://…:8090` | That is on purpose, because it has no HTTPS. Do [step 4](#4-https) |
| `https` is unhealthy | `docker compose logs https`. "File to import not found" means a wrong `HTTPS_CERTIFICATE`, "unrecognized global option" means that `PUBLIC_ADDRESS` is empty, and "no such file" means that `certs/` misses a file |
| The browser says the connection isn't secure or fails | `docker compose logs https`. With `public`, the name must lead to this server, and the internet must reach ports 80 and 443. With `internal`, the computer must trust the [root certificate](#only-your-own-network-can-reach-it) |
| An Admin forgot their password | `docker compose exec app dotnet WikiNatin.Web.dll reset-password ana@example.com` gives a temporary one |
| Nobody gets the email with the link | `docker compose exec app dotnet WikiNatin.Web.dll test-email you@example.com` says what is wrong. Someone gets 3 in an hour at most |
| Uploads say that they can't be checked for viruses | `docker compose ps` shows whether `scan` is healthy. After a start it needs a minute. `docker compose logs scan` says more, and when it stops by itself, there is not enough memory |
| Uploads fail with your own `FILES_FOLDER` | The app must own it: `sudo chown -R 1654 /srv/wikinatin/files` |

To report a bug, open an [issue](https://github.com/Dyastinn/WikiNatin/issues) with the version from Settings, About. Leave out names, addresses and page text.
