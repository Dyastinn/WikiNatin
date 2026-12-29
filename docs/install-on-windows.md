# Install WikiNatin on Windows without Docker

For a Windows Server where Docker isn't allowed or wanted. **With Docker on a Linux server it is less work**, because HTTPS, backups and the database are ready-made there: see [install.md](install.md).

Without Docker, some things are your own job: HTTPS, updating .NET, Postgres and the web server, and turning on backups.

There are two ways to run it. Choose one, and skip the parts about the other:

| | Choose it when |
| --- | --- |
| **In IIS** | Your company already runs its websites in IIS. The wiki is one more site there, with your own certificate |
| **As a service** | The server has no IIS. The wiki runs as a Windows service, and Caddy takes care of HTTPS |

1. [What you need](#1-what-you-need)
2. [Install .NET and Postgres](#2-install-net-and-postgres)
3. [Install WikiNatin](#3-install-wikinatin)
4. [Create the Admin](#4-create-the-admin)
5. [HTTPS](#5-https)
6. [Other settings](#6-other-settings)
7. [Backups](#7-backups)
8. [Upgrade](#8-upgrade)
9. [When something is wrong](#9-when-something-is-wrong)

Every command here is for **PowerShell, opened with "Run as administrator"**.

## 1. What you need

- **Windows Server 2025 or 2022**, on Intel or AMD. We test 2025. Windows 11 works for trying it out.
- 4 GB of memory and 10 GB of free disk space, plus room for uploads and backups.
- For a team, a name that leads to the server, such as `wiki.example.com`.

## 2. Install .NET and Postgres

Download and install **PostgreSQL 18** from [postgresql.org](https://www.postgresql.org/download/windows/). 16 and 17 work too. Keep the port and everything it suggests, and remember the password you choose. You don't need the Stack Builder at the end.

.NET is on [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/10.0), on the right side of that page under "Run apps". Which one you need depends on your choice.

### In IIS

First turn on the parts of IIS that it needs. What is already there stays as it is:

```powershell
Install-WindowsFeature Web-Server, Web-AppInit, Web-Windows-Auth, Web-Mgmt-Console
```

**After that**, install the **ASP.NET Core 10 Hosting Bundle**. It restarts IIS, so your other sites are away for a moment. When it was already there before IIS, install it again.

### As a service

Install the **ASP.NET Core Runtime 10** for Windows x64.

### Then

Open a new PowerShell after that, so it knows them.

## 3. Install WikiNatin

```powershell
cd ~
curl.exe -fLO https://github.com/Dyastinn/WikiNatin/releases/latest/download/wikinatin-windows.zip
Expand-Archive wikinatin-windows.zip 'C:\Program Files' -Force
cd 'C:\Program Files\WikiNatin\windows'
```

### In IIS

```powershell
.\wikinatin install iis
```

It asks how people sign in:

- **With an email and a password of the wiki.** This always works.
- **With their Windows account,** from the Active Directory of your company. They type no password on a computer of the company. The server has to be in the domain. See [windows-login.md](windows-login.md) for what else it needs.

Not sure? Choose the password. `.\wikinatin sign-in windows` and `.\wikinatin sign-in password` change it later.

This makes a site and an application pool, both named WikiNatin. The pool never sleeps and never runs two copies, because the wiki also works when nobody has it open. Leave those settings as they are.

### As a service

```powershell
.\wikinatin install
```

### What it did

It asks for the Postgres password you chose, only to make a database and a user for the wiki. It doesn't keep it. The wiki gets its own Windows user with few rights, and starts again by itself after a reboot.

The app is in `C:\Program Files\WikiNatin`. Your settings, the uploads and the backups are in `C:\ProgramData\WikiNatin`, which only administrators and the wiki can open.

## 4. Create the Admin

For now, only the server itself can open the wiki. Open <http://localhost:8090> on the server.

It asks for a name, email and password. That account becomes Admin. **Do this before step 5: whoever opens it first becomes Admin.**

## 5. HTTPS

Without HTTPS, others on the network can read passwords and pages. Open the settings from the same PowerShell, because only administrators can change them: `notepad C:\ProgramData\WikiNatin\wikinatin.ini`. Add the address, with your own name, and save:

```
PublicAddress=https://wiki.example.com
```

### In IIS

The certificate has to be on the server, for the name of the wiki or for all names of your company (`*.example.com`). This shows the ones that are there:

```powershell
Get-ChildItem Cert:\LocalMachine\My | Format-List Subject, DnsNameList, NotAfter, Thumbprint
```

To add one from a `.pfx` file, double-click it and choose "Local Machine".

Then give the site its name and certificate, with your own name and the thumbprint from above. `http://` is there too, because the wiki sends people on to `https://`:

```powershell
New-WebBinding WikiNatin -Protocol http -Port 80 -HostHeader wiki.example.com
New-WebBinding WikiNatin -Protocol https -Port 443 -HostHeader wiki.example.com -SslFlags 1
(Get-WebBinding WikiNatin -Protocol https).AddSslCertificate('THUMBPRINT', 'My')
cd 'C:\Program Files\WikiNatin\windows'
.\wikinatin restart
```

In IIS Manager, this is under Sites, WikiNatin, Bindings. There you also choose the new certificate when this one expires: IIS doesn't renew it.

Your other sites stay as they are. When IIS itself is behind another proxy or load balancer that does the HTTPS, remove `BehindProxy=false` from `wikinatin.ini`.

### As a service

A proxy in front of WikiNatin takes care of it. This is with [Caddy](https://caddyserver.com), which gets and renews the certificate by itself:

```powershell
New-Item 'C:\Program Files\Caddy', C:\ProgramData\Caddy -ItemType Directory -Force
curl.exe -fLo 'C:\Program Files\Caddy\caddy.exe' 'https://caddyserver.com/api/download?os=windows&arch=amd64'
```

Ports 80 and 443 have to be free. `Get-NetTCPConnection -LocalPort 80,443 -State Listen` shows whether something uses them. Often that is IIS. If you need it for other sites, install the wiki in IIS too. Otherwise, turn it off with `Stop-Service W3SVC` and `Set-Service W3SVC -StartupType Disabled`. With another proxy, let it send the requests to `http://127.0.0.1:8090` instead of using Caddy.

Open Notepad with "Run as administrator", and make the file `C:\Program Files\Caddy\Caddyfile`, without `.txt` after it, with your own name:

```
{
	storage file_system C:/ProgramData/Caddy
}

wiki.example.com {
	reverse_proxy 127.0.0.1:8090
}
```

- **The internet can reach the server** on ports 80 and 443: there is nothing more to set.
- **Only your own network can reach it:** add the line `tls internal` above `reverse_proxy`. Browsers warn until each computer trusts Caddy's [root certificate](install.md#only-your-own-network-can-reach-it), which is `C:\ProgramData\Caddy\pki\authorities\local\root.crt`.
- **Your company has a certificate:** put `cert.pem` and `key.pem` in `C:\ProgramData\Caddy`, and add the line `tls C:/ProgramData/Caddy/cert.pem C:/ProgramData/Caddy/key.pem` there.

Caddy also becomes a service, with its own Windows user:

```powershell
New-Service caddy -BinaryPathName '"C:\Program Files\Caddy\caddy.exe" run --config "C:\Program Files\Caddy\Caddyfile"' -StartupType Automatic
sc.exe config caddy obj= 'NT SERVICE\caddy'
icacls.exe C:\ProgramData\Caddy /inheritance:r /grant '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-18:(OI)(CI)F' 'NT SERVICE\caddy:(OI)(CI)M'
New-NetFirewallRule -DisplayName 'WikiNatin HTTPS' -Direction Inbound -Protocol TCP -LocalPort 80,443 -Action Allow
Start-Service caddy
cd 'C:\Program Files\WikiNatin\windows'
.\wikinatin restart
```

### Sign in

Open your address and sign in. From now on, signing in works only through that address.

## 6. Other settings

All of them are in `C:\ProgramData\WikiNatin\wikinatin.ini`, with what they do. After a change, run `.\wikinatin restart` in `C:\Program Files\WikiNatin\windows`.

[settings.md](settings.md) has all of them, also with their names in the Docker install. Some messages of the app use those.

What to fill in for [email](install.md#7-email) is the same, but without `'` around a password. To test it, run `.\wikinatin test-email you@example.com` there. Signing in with a company account is in [company-login.md](company-login.md), and with a Windows account in [windows-login.md](windows-login.md).

## 7. Backups

**Daily backups are off until you turn them on.** Without them, a broken disk or a mistake can cost you the whole wiki. Unless something else already backs up the server:

```powershell
cd 'C:\Program Files\WikiNatin\windows'
.\wikinatin daily-backup on
```

Each backup is a file in `C:\ProgramData\WikiNatin\backups` with everything: the database and the uploaded files. After 14 days it is deleted. **Copy that folder to another machine.** To choose another folder or number of days, see `wikinatin.ini`.

To make one now, also with daily backups off:

```powershell
.\wikinatin backup
```

"WikiNatin backup" in the Task Scheduler says whether the last one worked: `0x0` is good. Look at it now and then. A backup holds every page and the hashed passwords, so keep it as safe as the wiki. It doesn't hold `wikinatin.ini`.

### Restore

On a new server, do steps 2 and 3, and put the backup in `C:\ProgramData\WikiNatin\backups`. Then, in `C:\Program Files\WikiNatin\windows`:

```
.\wikinatin stop
.\wikinatin restore wikinatin-2026-12-22-180000.tar
.\wikinatin start
```

When there is already a wiki, add `--replace`. What was added after the backup is then gone.

A backup made with Docker or on Ubuntu works here, and the other way around, unless its Postgres is newer than yours. The Docker install has Postgres 18.

## 8. Upgrade

Read [CHANGELOG.md](../CHANGELOG.md) first. Then:

```powershell
cd 'C:\Program Files\WikiNatin\windows'
.\wikinatin upgrade
```

It downloads the newest version, makes a backup, replaces the old version and starts the wiki again. People can't use it for about a minute. Pages, files, accounts and settings stay, and the database is updated while it starts.

- **The server has no internet?** Download [wikinatin-windows.zip](https://github.com/Dyastinn/WikiNatin/releases/latest) on another computer, copy it to the server, and run `.\wikinatin upgrade C:\Users\you\Downloads\wikinatin-windows.zip`.
- **It only shows a list of commands?** Version 0.1.0 doesn't have this one yet. Do [its own steps](https://github.com/Dyastinn/WikiNatin/blob/v0.1.0/docs/install-on-windows.md#8-upgrade) this one time.
- **The new version doesn't work for you?** Do the same with the file of the [old version](https://github.com/Dyastinn/WikiNatin/releases). Then [restore](#restore) the backup from before the upgrade, with `--replace`.

Windows doesn't update the rest by itself. Now and then, install the newest .NET 10 (in IIS, the Hosting Bundle) and the newest version of the same Postgres, such as 18.2 over 18.1. Download Caddy again when you use it.

## 9. When something is wrong

| What you see | What to do |
| --- | --- |
| An error number, or it doesn't start | Event Viewer, Windows Logs, Application, source "WikiNatin.Web", ".NET Runtime" or "IIS AspNetCore Module V2" |
| "Open PowerShell with Run as administrator" | Do that, and run the command again |
| "The database is not ready" | In Services, see whether "postgresql" runs |
| Signing in brings you back to the sign-in page | You use another address than `PublicAddress`, or `http://` |
| The browser says the connection fails | `Get-Service caddy` shows whether it runs. If not, run `cd 'C:\Program Files\Caddy'` and `.\caddy.exe run` to see why. Often [another program uses port 80](#5-https) |
| 502 from Caddy | `Get-Service WikiNatin` shows whether it runs |
| 503 from IIS | The application pool stopped, often after a mistake in `wikinatin.ini`. The Event Viewer says why. Then `.\wikinatin start` |
| 500.19 or 500.31 from IIS | Install the newest ASP.NET Core 10 Hosting Bundle (again) |
| Port 8090 is in use | As a service, change it in `wikinatin.ini` and in the Caddyfile. In IIS, change the binding of the site |
| An Admin forgot their password | `.\wikinatin reset-password ana@example.com` gives a temporary one |

To report a bug, open an [issue](https://github.com/Dyastinn/WikiNatin/issues) with the version from Settings, About. Leave out names, addresses and page text.
