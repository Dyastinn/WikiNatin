# Testing

Every feature with logic ships with its tests in the same step. The goal is to cover each behavior that could break, not to reach a number of tests or a coverage percentage.

## Kinds of tests

| Kind | Project | Use it for | Tools |
| --- | --- | --- | --- |
| Unit | WikiNatin.Tests | Logic with no database or web server: slugs, sanitizing, plain text, splitting a search, chunking, rank fusion | xUnit |
| Database | WikiNatin.IntegrationTests | Migrations, SQL, tree queries, permissions, search | xUnit + Testcontainers |
| Page | WikiNatin.IntegrationTests | A real request through the app: status code, HTML, headers, redirects, saved data | `WebApplicationFactory`, plus Testcontainers once a page needs data |
| Install | `tests/install-test.sh` | Installing, HTTPS, the virus scan, upgrading from the newest release, backing up and restoring, with real containers. Takes about two minutes and has its own job in CI. To upgrade from another version, put its tag or commit after it | bash, Docker Compose |
| Manual | "Done when" in the features file | What needs a real browser: typing in Tiptap, paste and drop, keyboard use, looks | A person |

Pick the cheapest kind that can catch the bug. Never use EF Core's in-memory provider or SQLite in place of Postgres: they behave differently, so a passing test proves little.

## What each feature needs

- The normal case works.
- Bad input is refused and nothing is saved: empty, too long, not found, already deleted.
- From M5, permissions: a user without access and a user one level short, on every path in [permissions.md](permissions.md).
- Text a user typed is shown as text, never run as HTML.
- A fixed bug gets a test that failed before the fix.

## Running them

Docker has to be running. The tests start their own database, so your own data isn't touched.

| What | Command |
| --- | --- |
| Everything | `dotnet test` |
| One feature | `dotnet test tests/WikiNatin.IntegrationTests --filter .Roles.` |
| One class | `dotnet test tests/WikiNatin.IntegrationTests --filter .CopyTests.` |
| One test | `dotnet test tests/WikiNatin.IntegrationTests --filter Page_is_copied_with_only_its_newest_version` |
| Only show which tests would run | add `--list-tests` |

While working, run only what the change affects:

- the folder of each feature you changed
- for shared code, such as permissions or `Shared/Components`, also the features that use it
- `.App.` and the unit tests, which are quick and check every page, text and migration

Run everything before it goes into main: features use each other's code, so a change in one can break another. CI does that for each pull request and each push to main, not for other branches.

### One folder per feature

The name in the filter is the name of a folder in `tests/WikiNatin.IntegrationTests`. Keep the dot on both sides, so it matches the folder and not a part of some other name.

| Folder | Tests |
| --- | --- |
| `Spaces`, `Sections`, `Pages`, `Files`, `Search`, `Shortcuts`, `Templates`, `Comments`, `Export`, `Audit`, `Permissions`, `Roles`, `Users`, `Accounts` | The feature with the same name in `src/WikiNatin.Web/Features` |
| `App` | What isn't one feature: the home page, security headers, sign-in on every address, migrations, texts |
| `Setup` | No tests, only what they share: starting the app and database, making users and content, sending forms |

To add tests:

1. Put the file in the folder of its feature. For a new feature, make a folder with the same name as in `Features`.
2. Give it that folder's namespace, such as `namespace WikiNatin.IntegrationTests.Roles;`. The filter works by namespace, and `dotnet format` and CI fail when it doesn't match the folder.

The unit tests in `WikiNatin.Tests` have no folders: all of them run in about a second, with `dotnet test tests/WikiNatin.Tests`.

## Rules

- Name a test after the behavior: `Deleted_space_returns_404`.
- Use `[Theory]` tables for many inputs with one rule, such as slugs, misspellings and the permission matrix.
- Tests don't depend on each other or on order. Each creates the data it needs.
- Start one Postgres container for the whole run, not one per test, to keep it fast.
- See each new test fail once, by breaking the code, before trusting it.
- Don't test the framework, simple properties or exact page markup.
- A failing test is never skipped or deleted to make CI green.
