# Tech stack

WikiNatin runs on .NET 10 with Razor Pages, PostgreSQL and EF Core.

| Layer | Choice | Why |
| --- | --- | --- |
| Runtime | .NET 10 (LTS, C# 14) | Every package we need already supports it; supported until Nov 2028. One planned upgrade to .NET 12 LTS after it ships in Nov 2027 |
| Web | ASP.NET Core Razor Pages + htmx | Server-rendered like BookStack; htmx (one file kept in the repo) for partial updates such as the sidebar tree |
| Database | PostgreSQL 18 with the pgvector extension (image `pgvector/pgvector:pg18`) | One database for pages, search and AI vectors |
| Data access | EF Core (Npgsql) + raw SQL + Postgres functions where needed | See the rule below |
| Migrations | EF Core migrations | Schema and SQL functions versioned together |
| Editor | Tiptap (pre-bundled ES module committed to `wwwroot/lib/`), stored as sanitized HTML | Rich editing without building an editor, and without a JavaScript build |
| Styling | Our own CSS in three files: tokens, base, components | No Node or build step; see [ui.md](ui.md) |
| Auth | ASP.NET Core Identity (local accounts), OIDC later | Built-in accounts first; company sign-in later |
| UI text | ASP.NET Core localization (.resx), English first | Tagalog UI later means adding one file |
| Keyword search | Postgres full-text search + pg\_trgm | Handles Taglish, misspellings and short forms; see [search.md](search.md) |
| AI | Microsoft.Extensions.AI, Ollama by default, cloud providers by config | Local by default keeps company docs on-prem |
| Deployment | Docker Compose: app + Postgres, with volumes | One-server install |
| Tests | xUnit + `WebApplicationFactory` + Testcontainers (real Postgres) | Permissions and SQL must be tested against the real database; see [testing.md](testing.md) |

## Rule for complex queries

EF Core is the default, with Postgres functions (stored procedures) when queries get too complicated. They keep logic out of C#, which makes them harder to debug, test and review. Use this order:

1. LINQ through EF Core.
2. Raw SQL called from C# (`FromSql`, `SqlQuery`) when LINQ can't express it, such as recursive tree queries.
3. A Postgres function only when the same logic must run inside the database from several places. The permission check is the likely first case, since page views, search and AI retrieval all need it.

Every function is created in an EF migration (`migrationBuilder.Sql`), so it is versioned with the schema and runs in the test database.

## .NET rules

Target .NET 10 (LTS) and use no preview features. Plan one upgrade to .NET 12 LTS after it ships in Nov 2027.
