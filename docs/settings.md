# All settings

Everything you can set, in one place. WikiNatin works without any of it.

## Where they are

| Installed | File | After a change |
| --- | --- | --- |
| With Docker | `.env`, next to `compose.yaml` | `docker compose up -d --wait` |
| On Ubuntu | `/etc/wikinatin.env` | `sudo systemctl restart wikinatin` |
| On Windows | `C:\ProgramData\WikiNatin\wikinatin.ini` | `.\wikinatin restart`, in `C:\Program Files\WikiNatin\windows` |

With Docker, copy `.env.example` to `.env` first. The other two files are already there. Each has all its settings with an explanation, turned off with a `#` or `;` in front.

With a mistake in it, WikiNatin often doesn't start. The log says which setting is wrong.

## Address and HTTPS

| What | With Docker | On Ubuntu | On Windows |
| --- | --- | --- | --- |
| The address people type, with `https://` | `PUBLIC_ADDRESS` | `PublicAddress` | `PublicAddress` |
| Where the wiki listens on the server. Normally `127.0.0.1:8090`, so only the server itself | `WIKINATIN_PORT` | `ASPNETCORE_URLS` | `Kestrel:Endpoints:Http:Url`. In IIS, the bindings of the site |
| Turns the built-in HTTPS on: `https` | `COMPOSE_PROFILES` | Your own proxy | IIS, or your own proxy |
| Where the certificate comes from: `public`, `internal` or `own`. Normally `public` | `HTTPS_CERTIFICATE` | | |
| Other ports than 80 and 443 | `HTTP_PORT`, `HTTPS_PORT` | | |
| If a proxy says who the visitor is. Normally `true`, and `false` in IIS. The installer sets it | | | `BehindProxy` |

More: [with Docker](install.md#4-https), [on Ubuntu](install-without-docker.md#6-https), [on Windows](install-on-windows.md#5-https).

## Files

| What | With Docker | On Ubuntu | On Windows |
| --- | --- | --- | --- |
| Where uploads are kept. Changing it doesn't move what is there | `FILES_FOLDER` | `Files__Folder` | `Files:Folder` |
| The highest file size an Admin can choose, in megabytes. Normally 100, up to 1000 | `MAX_FILE_MEGABYTES` | `Files__MaxMegabytes` | `Files:MaxMegabytes` |
| The [virus scanner](install.md#6-virus-scan) for uploads, ClamAV | `CLAMAV_ADDRESS`, with `scan` in `COMPOSE_PROFILES` | `Files__ScannerAddress` | `Files:ScannerAddress` |

## Backups

| What | With Docker | On Ubuntu | On Windows |
| --- | --- | --- | --- |
| A backup every day. **Off until you turn it on** | `DAILY_BACKUP=on` | `sudo systemctl enable --now wikinatin-backup.timer` | `.\wikinatin daily-backup on` |
| Where they go | `BACKUP_FOLDER` | `BACKUP_FOLDER` | `BackupFolder` |
| After how many days they are deleted. Normally 14 | `KEEP_DAYS` | `KEEP_DAYS` | `KeepDays` |

## Email

Only for "Forgot password?". [What to fill in](install.md#7-email).

| What | With Docker | On Ubuntu | On Windows |
| --- | --- | --- | --- |
| The mail server and its port. Normally port 587 | `SMTP_HOST`, `SMTP_PORT` | `Mail__Host`, `Mail__Port` | `Mail:Host`, `Mail:Port` |
| How to sign in there | `SMTP_USER`, `SMTP_PASSWORD` | `Mail__User`, `Mail__Password` | `Mail:User`, `Mail:Password` |
| The address it comes from | `MAIL_FROM` | `Mail__From` | `Mail:From` |
| `tls`, or `none` for a server in your own network that can't encrypt. Normally `tls` | `SMTP_SECURITY` | `Mail__Security` | `Mail:Security` |

## Signing in

Normally with an email and a password. Or with a [Microsoft or Google account](company-login.md), or a [Windows account](windows-login.md), not both.

| What | With Docker | On Ubuntu | On Windows |
| --- | --- | --- | --- |
| The name on the button | `OIDC_NAME` | `CompanyLogin__Name` | `CompanyLogin:Name` |
| The address of the company login | `OIDC_AUTHORITY` | `CompanyLogin__Authority` | `CompanyLogin:Authority` |
| What it calls the wiki, and the secret | `OIDC_CLIENT_ID`, `OIDC_CLIENT_SECRET` | `CompanyLogin__ClientId`, `CompanyLogin__ClientSecret` | `CompanyLogin:ClientId`, `CompanyLogin:ClientSecret` |
| With a Windows account, only in IIS | | | `WindowsLogin`. Use `.\wikinatin sign-in windows`, because IIS has to change too |

## New versions

| What | With Docker | On Ubuntu | On Windows |
| --- | --- | --- | --- |
| Asks GitHub once a day if a new version is out, and shows Admins a badge. Normally `true` | `CHECK_FOR_UPDATES` | `CheckForUpdates` | `CheckForUpdates` |

It never upgrades by itself. GitHub sees the address of your server, and nothing from the wiki. A server without internet works as always, only without the badge.

## Database and log

Leave these alone, unless you have a reason.

| What | With Docker | On Ubuntu | On Windows |
| --- | --- | --- | --- |
| The database. With Docker only its password, and only before the first start | `POSTGRES_PASSWORD` | `ConnectionStrings__Database` | `ConnectionStrings:Database` |
| The port of the database, for tools on the server itself. Normally 5433 | `POSTGRES_PORT` | | |
| How the log is written: `simple`, or `json` for programs that collect logs | `LOG_FORMAT` | | |

## In the wiki itself

An Admin changes these in Settings, without a restart:

| Where | What | At the start |
| --- | --- | --- |
| Files | The highest file size, how many files on one page, and which types | 20 MB, 100 files, and common types such as PDF, Office and pictures |
| Users and Roles | Who can sign in, and what they can open or change | Only you, as Admin |
| Search | Words that mean the same, such as "wifi" and "wi-fi" | A list to start with |
| Templates | The start of a new page | None |
| Audit log | How many years it is kept | 2 years |
| Recycle bin | How many days deleted pages wait there | 90 days |

Light or dark is for each person, in Account settings.
