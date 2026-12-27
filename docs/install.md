# Install WikiNatin

From nothing to a running wiki with HTTPS and, if you want, daily backups, on Linux, Windows or a Mac. The commands are the same everywhere. On Windows, type them in PowerShell.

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

Docker not allowed on your server? It also installs without it, with a bit more work: on [Ubuntu Server](install-without-docker.md) and [Windows Server](install-on-windows.md).

Only trying it out on your own computer? Do steps 1 to 3 and stop there.

## 1. What you need

- **Docker.** On Windows and a Mac, install [Docker Desktop](https://docs.docker.com/get-started/get-docker/) and start it. On a Linux server, install [Docker Engine](https://docs.docker.com/engine/install/). `docker compose version` has to answer.
- 2 GB of memory and 10 GB of free disk space, plus room for uploads and backups. The first start needs the internet.

For a team, you also need:

- **A computer that is always on.** We recommend a Linux server, also a virtual one on a Windows server. Docker Desktop doesn't run on Windows Server, only starts after someone signs in, and [isn't free for bigger companies](https://docs.docker.com/subscription/desktop-license/).
- **A name for the wiki** that leads to that computer, such as `wiki.example.com`. Ask whoever manages your DNS.

## 2. Get WikiNatin

```bash
curl -fLO https://github.com/Dyastinn/WikiNatin/releases/latest/download/wikinatin.tar.gz
tar -xzf wikinatin.tar.gz
cd wikinatin
```

On Windows, write `curl.exe` instead of `curl`, here and in step 9.

There is nothing to set up first. The database makes its own random password.

## 3. Start it and create the Admin

```bash
docker compose up -d --wait
```

The first time, it downloads everything. It ends with every container "Healthy", and they start again by themselves after a reboot.

For now, only the machine itself can open it:

- **On your own computer:** open <http://localhost:8090>.
- **On a server:** run `ssh -L 8090:localhost:8090 you@server` on your own computer, keep it open, and open <http://localhost:8090> there.

It asks for a name, email and password. That account becomes Admin. **Do this before step 4: whoever opens it first becomes Admin.**

To use another port than 8090, see [step 5](#5-change-the-address).

## 4. HTTPS

Without HTTPS, others on the network can read passwords and pages. WikiNatin comes with [Caddy](https://caddyserver.com), which takes care of it.

Settings are in a file named `.env`. Make it from the example, which explains each one:

```bash
cp .env.example .env
```

Open `.env` in a text editor and add these lines, with your own name:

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

Install that file on each computer as a trusted root certificate. On Windows, open it and choose Install Certificate, Local Machine, "Trusted Root Certification Authorities". On a Mac, open it in Keychain Access and set it to "Always Trust". A company can do this for all computers at once with Group Policy.

### Your company has a certificate for the name

Put these two files in the folder `certs`:

- `cert.pem`: the certificate, with any certificates in between after it.
- `key.pem`: its key.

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
        proxy_set_header X-Forwarded-For $remote_addr;
    }
}
```

The line with `X-Forwarded-For` tells WikiNatin who the visitor is. Without it, everyone counts as one computer, and 20 wrong passwords in 5 minutes stop all of them from signing in for a moment. Caddy sends it by itself.

</details>

## 5. Change the address

You never have to: <http://localhost:8090> is fine for trying it out, and with HTTPS people use your own name. To change it anyway, change [`.env`](#4-https) and run:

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

Optional. [ClamAV](https://www.clamav.net) can check every file and image before it is added. It uses about 1 GB of memory, because it keeps the whole list of known viruses there, and about 2 GB for a moment when that list updates. A server with 4 GB is enough for both; ClamAV itself advises more. Add to `.env`, with `https` only when you use it:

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

### Company account

People can also sign in with the account they have at work, such as Microsoft or Google: see [company-login.md](company-login.md).

## 8. Backups

**Daily backups are off until you turn them on.** Without them, a broken disk or a mistake can cost you the whole wiki. Unless something else already backs up the server, add this line to `.env`, and run `docker compose up -d --wait`:

```
DAILY_BACKUP=on
```

WikiNatin then makes a backup every day, while it keeps running. Each one is a file in the folder `backups`, such as `wikinatin-2026-12-22-180000.tar`, with everything: the database and the uploaded files. After 14 days it is deleted.

**Copy that folder to another machine**, with the program you already use for backups. A backup on the same disk is lost together with the wiki.

To make one now, also with daily backups off:

```bash
docker compose run --rm backup now
```

- To keep them on another disk, make a folder **on that disk**, and put it in `.env`, such as `BACKUP_FOLDER=/mnt/backup/wikinatin`. Then run `docker compose up -d --wait`, and make a backup to see that it arrives there. Use a folder on the disk and not the disk itself (`/mnt/backup`): when the disk isn't connected, the folder is missing, and you get an error instead of a backup in the wrong place. Connect the disk and run `docker compose up -d --wait` again.
- To keep them for another number of days, set `KEEP_DAYS` in `.env`.
- To turn daily backups off again, remove the line `DAILY_BACKUP=on` and run `docker compose up -d --wait`. Backups that are there stay, until you make a new one.
- When a backup fails, `docker compose ps` says that `backup` is unhealthy, and `docker compose logs backup` says why. Look at it now and then.
- A backup holds every page and the hashed passwords, so keep it as safe as the wiki. It doesn't hold `.env`.

### Restore

On a new machine, do [step 2](#2-get-wikinatin), and put the backup in the folder `backups`. Then:

```bash
docker compose run --rm backup restore wikinatin-2026-12-22-180000.tar
docker compose up -d --wait
```

Everything is as it was at that moment, and everyone keeps their password. A backup of an older version is updated while it starts. A backup of a newer version doesn't work, so upgrade first.

On a machine that already has a wiki, stop it first, and add `--replace`. What was added after the backup is then gone.

```bash
docker compose stop app
docker compose run --rm backup restore wikinatin-2026-12-22-180000.tar --replace
docker compose up -d --wait
```

Try this once every few months on another computer. Only a backup you have restored is one you can trust.

## 9. Upgrade

Read [CHANGELOG.md](../CHANGELOG.md) first. Then, in the folder `wikinatin`, make a backup and unpack the new version over the old one:

```bash
docker compose run --rm backup now
cd ..
curl -fLO https://github.com/Dyastinn/WikiNatin/releases/latest/download/wikinatin.tar.gz
tar -xzf wikinatin.tar.gz
cd wikinatin
docker compose pull
docker compose up -d --wait
```

Your `.env`, `backups` and `certs` stay. `pull` also gets security fixes for Postgres and Caddy. The database is updated while it starts. Pages, files and accounts stay, and nobody is signed out. The version is in Settings, About.

If the new version doesn't work for you, go back to the old one, such as 0.1.0, and to the backup from before the upgrade:

```bash
docker compose stop app
cd ..
curl -fLO https://github.com/Dyastinn/WikiNatin/releases/download/v0.1.0/wikinatin.tar.gz
tar -xzf wikinatin.tar.gz
cd wikinatin
docker compose run --rm backup restore wikinatin-2026-12-22-180000.tar --replace
docker compose up -d --wait
```

Don't change `postgres:18-trixie` in `compose.yaml`. A newer Postgres can't read the data of an older one, and another system can sort words differently, which damages the search.

## 10. When something is wrong

| What you see | What to do |
| --- | --- |
| An error number | `docker compose logs app`, and look for that number |
| "The database is not ready" | `docker compose ps` shows whether `db` is healthy, `docker compose logs db` says why not |
| `db` says "password authentication failed" | `POSTGRES_PASSWORD` in `.env` was added, changed or removed after the first start. Undo that |
| Signing in brings you back to the sign-in page | You use another address than `PUBLIC_ADDRESS`, or `http://`. To change it, see [step 5](#5-change-the-address) |
| The app doesn't start and says "PUBLIC_ADDRESS must be like…" | It needs `https://` and only the name |
| The port is in use | For 8090, 80 or 443, choose [another port](#5-change-the-address). For 5433, set `POSTGRES_PORT=5434` in `.env` |
| Other computers can't open `http://…:8090` | That is on purpose, because it has no HTTPS. Do [step 4](#4-https) |
| `https` is unhealthy | `docker compose logs https`. "File to import not found" means a wrong `HTTPS_CERTIFICATE`, "unrecognized global option" means that `PUBLIC_ADDRESS` is empty, and "no such file" means that `certs/` misses a file |
| The browser says the connection isn't secure or fails | `docker compose logs https`. With `public`, the name must lead to this server, and the internet must reach ports 80 and 443. With `internal`, the computer must trust the [root certificate](#only-your-own-network-can-reach-it) |
| An Admin forgot their password | `docker compose exec app dotnet WikiNatin.Web.dll reset-password ana@example.com` gives a temporary one |
| Nobody gets the email with the link | `docker compose exec app dotnet WikiNatin.Web.dll test-email you@example.com` says what is wrong. Someone gets 3 in an hour at most |
| Uploads say that they can't be checked for viruses | `docker compose ps` shows whether `scan` is healthy. After a start it needs a minute. `docker compose logs scan` says more, and when it stops by itself, there is not enough memory |
| Uploads fail with your own `FILES_FOLDER` | On Linux, the app must own it: `sudo chown -R 1654 /srv/wikinatin/files` |
| `backup` is unhealthy | `docker compose logs backup`. Often the disk is full |

To report a bug, open an [issue](https://github.com/Dyastinn/WikiNatin/issues) with the version from Settings, About. Leave out names, addresses and page text.
