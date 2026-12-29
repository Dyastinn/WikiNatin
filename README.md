# WikiNatin

**Para sa mga susunod** (For those who come after)

An open-source wiki for a team's support docs, how-tos and runbooks, on your own server. *Natin* is Tagalog for "ours", so it is *our wiki*: what one person learns is there for whoever comes next.

![A page in WikiNatin, with the tree of its space on the left and what you can do on the right](docs/images/page.png)

- **Spaces, sections and pages.** Sections can hold more sections. Drag to arrange, move or copy anything.
- **An editor without markup,** with tables, images, code, colored notes and drafts that save themselves. Every old version is kept.
- **Access for each role,** on a space, a section or one page. What someone can't open, they never see, not even in search.
- **Search that understands how people type.** "pano" finds "paano", "rout" finds "router", and "sira" finds "broken".
- **Runs on one server** with Docker. No cloud service, and nothing is sent anywhere.

![Search results with the found words marked](docs/images/search.png)

**[Look around, or follow the install guide](https://dyastinn.github.io/WikiNatin/)** in a saved copy of a real WikiNatin.

It is in early development. Version 1.0 comes when it is installed for its first team.

## Try it

You need Docker, on Windows, a Mac or Linux. In PowerShell on Windows, write `curl.exe` instead of `curl`.

```bash
curl -fLO https://github.com/Dyastinn/WikiNatin/releases/latest/download/wikinatin.tar.gz
tar -xzf wikinatin.tar.gz
cd wikinatin
docker compose up -d --wait
```

Then open <http://localhost:8090> and create the Admin account. Only your own computer can open it.

Port 8090 in use? Make a file `.env` with `WIKINATIN_PORT=127.0.0.1:9000` in it, run the last command again, and open <http://localhost:9000>. [More about changing the address](docs/install.md#5-change-the-address).

## Install it for your team

Follow [docs/install.md](docs/install.md). It covers HTTPS, which is built in, backups and upgrades, and what to do when something is wrong.

Docker not allowed? It also installs without it, on [Ubuntu Server](docs/install-without-docker.md) and [Windows Server](docs/install-on-windows.md), there also in IIS.

[docs/settings.md](docs/settings.md) lists everything you can set.

People can sign in with their [company account](docs/company-login.md), such as Microsoft or Google, or in IIS with their [Windows account](docs/windows-login.md).

## Develop

You need Git, the .NET 10 SDK and Docker. The tests start their own Postgres. Before the first start, make a file `.env` with `POSTGRES_PASSWORD=change-me` in it, the password that `dotnet run` uses.

```bash
git clone https://github.com/Dyastinn/WikiNatin.git
cd WikiNatin
docker compose up -d db
dotnet run --project src/WikiNatin.Web
tests/run.sh        # the tests of what you changed
tests/run.sh full   # all of them
```

To run it from the source code as others get it: `docker compose up -d --build --wait`.

To test one feature, use the name of its folder in `tests/WikiNatin.IntegrationTests`, with a dot on both sides:

```bash
dotnet test tests/WikiNatin.IntegrationTests --filter .Roles.
```

The [developer guide](docs/developer-guide.md) shows where to find things, how the code works, and how to make your first change. More:

- [What each feature does, and why](docs/features.md)
- [Architecture](docs/design/architecture.md) and [decisions](docs/decisions.md)
- [Tests](docs/design/testing.md), [permissions](docs/design/permissions.md), [security](docs/design/security.md), [screens](docs/design/ui.md) and [tables](docs/design/schema.md)
- [What is next](docs/roadmap.md)

## Help

[CONTRIBUTING.md](CONTRIBUTING.md) says how to report a bug or send a change. Found a security problem? Please report it [in private](SECURITY.md).

## License

[MIT](LICENSE)
