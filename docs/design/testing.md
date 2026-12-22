# Testing

Every feature with logic ships with its tests in the same step. The goal is to cover each behavior that could break, not to reach a number of tests or a coverage percentage.

## Kinds of tests

| Kind | Project | Use it for | Tools |
| --- | --- | --- | --- |
| Unit | WikiNatin.Tests | Logic with no database or web server: slugs, sanitizing, plain text, chunking, rank fusion | xUnit |
| Database | WikiNatin.IntegrationTests | Migrations, SQL, tree queries, permissions, search | xUnit + Testcontainers |
| Page | WikiNatin.IntegrationTests | A real request through the app: status code, HTML, headers, redirects, saved data | `WebApplicationFactory`, plus Testcontainers once a page needs data |
| Manual | "Done when" in the features file | What needs a real browser: typing in Tiptap, paste and drop, keyboard use, looks | A person |

Pick the cheapest kind that can catch the bug. Never use EF Core's in-memory provider or SQLite in place of Postgres: they behave differently, so a passing test proves little.

## What each feature needs

- The normal case works.
- Bad input is refused and nothing is saved: empty, too long, not found, already deleted.
- From M5, permissions: a user without access and a user one level short, on every path in [permissions.md](permissions.md).
- Text a user typed is shown as text, never run as HTML.
- A fixed bug gets a test that failed before the fix.

## Rules

- Name a test after the behavior: `Deleted_space_returns_404`.
- Use `[Theory]` tables for many inputs with one rule, such as slugs, misspellings and the permission matrix.
- Tests don't depend on each other or on order. Each creates the data it needs.
- Start one Postgres container for the whole run, not one per test, to keep it fast.
- See each new test fail once, by breaking the code, before trusting it.
- Don't test the framework, simple properties or exact page markup.
- A failing test is never skipped or deleted to make CI green.
