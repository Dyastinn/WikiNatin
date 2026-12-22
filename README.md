# WikiNatin

**Para sa mga susunod** (For those who come after)

An open-source, self-hosted wiki for a team's support docs, how-tos and runbooks. It is in early development and not ready for real use yet.

## Run it

You need Docker.

```bash
cp .env.example .env
docker compose up --build
```

Then open <http://localhost:8090>.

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
