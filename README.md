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

When something goes wrong, the page shows an error number. Look for it in the log:

```sh
docker compose logs app
```

## Develop

You need the .NET 10 SDK and Docker. The tests start their own Postgres.

```bash
docker compose up -d db
dotnet run --project src/WikiNatin.Web
dotnet test
```

To test one feature, use the name of its folder in `tests/WikiNatin.IntegrationTests`, with a dot on both sides:

```bash
dotnet test tests/WikiNatin.IntegrationTests --filter .Roles.
```

More about testing is in [docs/design/testing.md](docs/design/testing.md).

The plan and design are in [docs/PLAN.md](docs/PLAN.md).

## License

[MIT](LICENSE)
