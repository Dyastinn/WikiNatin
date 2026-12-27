# Testing

Every feature with logic ships with its tests in the same step. The goal is to cover each behavior that could break, not to reach a number of tests or a coverage percentage.

## Kinds of tests

| Kind | Project | Use it for | Tools |
| --- | --- | --- | --- |
| Unit | WikiNatin.Tests | Logic with no database or web server: slugs, sanitizing, plain text, splitting a search | xUnit |
| Architecture | WikiNatin.Tests, `Architecture/` | The [rules of the code](architecture.md#rules-that-a-test-checks) | xUnit, and ArchUnitNET to read which class uses which |
| Database | WikiNatin.IntegrationTests | Migrations, SQL, tree queries, permissions, search | xUnit + Testcontainers |
| Page | WikiNatin.IntegrationTests | A real request through the app: status code, HTML, headers, redirects, saved data | `WebApplicationFactory`, plus Testcontainers once a page needs data |
| Install | `tests/install-test.sh` | Installing, HTTPS, the virus scan, upgrading from the newest release, backing up and restoring, with real containers. Takes about four minutes and has its own job in CI. To upgrade from another version, put its tag or commit after it | bash, Docker Compose |
| Install without Docker | `tests/install-without-docker-test.sh` | The commands of the guide itself, on a clean Ubuntu 24.04, or 26.04 with that after it. Takes about two minutes. 26.04 needs a computer with cgroup v2, as CI has | bash, systemd in a container |
| Install on Windows | `tests/install-on-windows-test.ps1` | The commands of the guide itself, on Windows Server: as a service, and in IIS with `-iis`. Only in CI, because it changes the computer it runs on | PowerShell |
| Manual | A browser | What needs a real browser: typing in Tiptap, paste and drop, keyboard use, looks | A person |

Pick the cheapest kind that can catch the bug. Never use EF Core's in-memory provider or SQLite in place of Postgres: they behave differently, so a passing test proves little.

## What each feature needs

- The normal case works.
- Bad input is refused and nothing is saved: empty, too long, not found, already deleted.
- Permissions: a user without access and a user one level short, on every path in [permissions.md](permissions.md).
- Text a user typed is shown as text, never run as HTML.
- A fixed bug gets a test that failed before the fix.

## Running them

Docker has to be running. The tests start their own database, so your own data isn't touched.

| What | Command | When |
| --- | --- | --- |
| What you changed since main | `tests/run.sh` | While working |
| The same and the smoke tests | `tests/run.sh branch` | Before pushing a branch. CI does the same |
| Only the smoke tests | `tests/run.sh smoke` | A quick look at the most important parts |
| Everything | `tests/run.sh full`, or `dotnet test` | Before anything goes into main. CI does the same for main, and every night |
| One feature | `dotnet test tests/WikiNatin.IntegrationTests --filter .Roles.` | |
| One class | `dotnet test tests/WikiNatin.IntegrationTests --filter .CopyTests.` | |
| One test | `dotnet test tests/WikiNatin.IntegrationTests --filter Page_is_copied_with_only_its_newest_version` | |

`tests/run.sh` needs Bash 4 and the GNU tools, as on Linux, WSL and Git Bash. A Mac needs newer ones than its own. With `--list` it only shows what it would run. It picks:

- the folder of each feature you changed, of the features that use it directly or use the same tables, and the test classes that name it or open one of its pages
- for a file in `wwwroot`, the test classes that name it
- `App`, `HiddenContentTests` and the unit tests for every change in a feature, because they look at every page
- everything, when the change can reach every page: the database, `Infrastructure`, `Shared`, and what the tests share
- nothing, when only documents changed

It leaves out features that only meet in the tables almost everything uses, such as `nodes` and `spaces`. So the full run before main stays. After changing `docker/` or `compose.yaml`, also run `tests/install-test.sh`, and after changing `linux/` or `docker/backup.sh`, `tests/install-without-docker-test.sh`.

### Order

What failed in the last run goes first, then what didn't run for the longest time, then the rest with the slowest first. `Setup/RunOrder.cs` reads that from `tests/TestResults`, which every run adds to and Git ignores. No test may depend on this order.

### Why it is fast

Starting the app takes longer than most tests. So a test with the usual settings gets an app that an earlier test is done with, with a new database and no files (`Setup/PostgresFixture.cs`). For the tests that means:

- Anything the app keeps in its memory goes on to the next test. Nothing important should be there anyway.
- A test about how the app starts asks for a new one: `StartAppAsync(isNew: true)`. Tests about setup or with other settings get a new one by themselves.
- `app.Errors` starts empty, so it doesn't have the errors from starting a reused app.

To wait for something in the database, use `app.AssertIsWaitingAsync` and not a fixed time.

### One folder per feature

The name in the filter is the name of a folder in `tests/WikiNatin.IntegrationTests`. Keep the dot on both sides, so it matches the folder and not a part of some other name.

| Folder | Tests |
| --- | --- |
| `Spaces`, `Sections`, `Pages`, `Files`, `Search`, `Shortcuts`, `Templates`, `Tags`, `RecycleBin`, `Comments`, `Export`, `Audit`, `Permissions`, `Roles`, `Users`, `Accounts` | The feature with the same name in `src/WikiNatin.Web/Features` |
| `App` | What isn't one feature: the home page, security headers, sign-in on every address, migrations, texts |
| `Setup` | No tests, only what they share: starting the app and database, making users and content, sending forms |

To add tests:

1. Put the file in the folder of its feature. For a new feature, make a folder with the same name as in `Features`.
2. Give it that folder's namespace, such as `namespace WikiNatin.IntegrationTests.Roles;`. The filter works by namespace, and `dotnet format` and CI fail when it doesn't match the folder.

The unit tests in `WikiNatin.Tests` have only the folder `Architecture`. All of them run in a few seconds, with `dotnet test tests/WikiNatin.Tests`.

## Rules

- Name a test after the behavior: `Deleted_space_returns_404`.
- Use `[Theory]` tables for many inputs with one rule, such as slugs, misspellings and the permission matrix.
- Tests don't depend on each other or on order. Each creates the data it needs.
- Start one Postgres container for the whole run, not one per test, to keep it fast.
- See each new test fail once, by breaking the code, before trusting it.
- Don't test the framework, simple properties or exact page markup.
- A failing test is never skipped or deleted to make CI green.
