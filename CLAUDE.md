# WikiNatin

Open-source, self-hosted team wiki. .NET 10 (LTS), Razor Pages + htmx, PostgreSQL, EF Core.

## Reading the docs

Read only what the task needs, not the whole docs/ folder.

- docs/developer-guide.md: where things are, how a request goes through the code, how to make a change. Start here.
- docs/features.md: the rules of each feature, and why. Read the part of the feature you change.
- docs/design/architecture.md: the layout, the rules of the code and the tables.
- docs/design/: permissions, security, search, ui, testing, schema (diagram) and user-flow (every address).
- docs/decisions.md: only when a decision (D1-D25) is named or questioned.
- docs/settings.md: every setting, with its name in each kind of install.
- docs/company-login.md: the guide for signing in with a company account (OIDC).
- docs/windows-login.md: the same with a Windows account, in IIS.
- docs/roadmap.md: what is still to do, the checklist for a release, and ideas.

When something changes, change every document that says otherwise, in the same commit.

## How we work

- The owner decides and reviews. Claude writes the code and its tests, one feature at a time, finished end to end (page, data, tests). Stop after each one so it can be tried.
- **Write for people.** A developer with 2 to 3 years of experience must understand and change the code without AI. Pick the simple way over the clever one.
- Tests to run:
  - `tests/run.sh`: while working. The tests of what changed since main. `--list` only shows which.
  - `tests/run.sh full`: before anything goes into main.
  - `tests/install-test.sh`: after changing `docker/` or `compose.yaml`.
  - `tests/install-without-docker-test.sh`: after changing `linux/`, `docker/backup.sh` or its guide.
  - `tests/install-on-windows-test.ps1`: only runs in CI. Look at it after changing `windows/` or its guide.
- Try the change in the app itself before calling it done.
- Afterwards, say briefly what was built, what to look at, and any tradeoff. No tutorials unless asked.
- Label confidence (high, medium, low) when a choice is uncertain. Challenge a decision that looks wrong.
- Commit only when the owner says so.

## Rules

- The rules of the code are in docs/design/architecture.md, "Code rules". Most have a test. When a test fails, fix the code. When the rule is wrong, change the rule, its test and the document together, and say so. Never loosen a rule only to make a test pass.
- Vertical slices with light CQRS (D14): one handler per action, called directly by the page. No mediator, no repository layer. Other features use only what is in `Shared/`, in one direction.
- Data access: LINQ first, then raw SQL, then a Postgres function in a migration. Only PostgreSQL (D21).
- Every way to show or change content checks permissions, and each has a test.
- Go through the checklist in docs/design/security.md before a feature is done.
- Create only what the change uses. Anything for later waits.
- .NET 10 only, no preview features. No Node, npm or JavaScript build: Tiptap, htmx and pdfmake are committed files in wwwroot/lib/.
- Our own CSS, with colors only in tokens.css. No Tailwind or Bootstrap.
- Reusable markup is a Razor partial or Tag Helper, and appears on /styleguide.
- UI text only in .resx files, in plain words: Space, Section, Page.
