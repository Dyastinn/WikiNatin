# WikiNatin

**Para sa mga susunod** (For those who come after)

An open-source, self-hosted wiki for a team's support docs, how-tos and runbooks. It is in early development and not ready for real use yet.

## Run it

You need Docker.

```bash
cp .env.example .env
docker compose up --build
```

Then open <http://localhost:8090>. The first time, it asks you to create the Admin account. Do this right away: whoever opens it first becomes Admin.

An Admin who forgot their password gets a temporary one with this command:

```sh
docker compose exec app dotnet WikiNatin.Web.dll reset-password ana@example.com
```

## Develop

You need the .NET 10 SDK and Docker. The tests start their own Postgres.

```bash
docker compose up -d db
dotnet run --project src/WikiNatin.Web
dotnet test
```

The plan and design are in [docs/PLAN.md](docs/PLAN.md).

## License

[MIT](LICENSE)
