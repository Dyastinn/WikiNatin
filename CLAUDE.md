# WikiNatin

Open-source, self-hosted team wiki. .NET 10 (LTS), Razor Pages + htmx, PostgreSQL, EF Core.
## Reading the docs
Read only what the task needs, not the whole docs/ folder.
- docs/PLAN.md: overview, milestones and a table of which file holds what. Start here if unsure.
- The current step is the first unticked one in docs/roadmap.md. Its milestone heading links the docs/features/m<N>-*.md file to read.
- Each features file starts with "Read with:", listing the docs/design/ files it needs. Read those, not the others.
- docs/roadmap.md: every step in order, and ideas for later.
- docs/decisions.md only when a decision (D1–D20) is referenced or questioned.
- When a decision changes, update docs/decisions.md and every file that depends on it.

## How we work
- Claude writes the code and the tests; I review.
- Agile: build one feature at a time from docs/roadmap.md, in order. Each is finished end to end (page, data, tests) and usable before the next starts. Stop after each one so I can try it.
- While working, run only the tests of the features the change affects. Run the full test suite before anything goes into main ("Running them" in docs/design/testing.md).
- Test commands:
  - `tests/run.sh`: while working. The tests of what changed since main, also what isn't committed. Add `--list` to only see which.
  - `tests/run.sh branch`: before a branch is pushed. The same and the smoke tests, as CI does.
  - `tests/run.sh smoke`: a quick look at the most important parts.
  - `tests/run.sh full`: before anything goes into main. CI also runs it on main and every night.
  - `dotnet test tests/WikiNatin.IntegrationTests --filter .Roles.`: one feature, by the name of its folder.
  - `tests/install-test.sh`: after changing `docker/` or `compose.yaml`, and before a release.
  - `tests/install-without-docker-test.sh`: after changing `linux/`, `docker/backup.sh` or its guide, and before a release.
  - `tests/install-on-windows-test.ps1`: only runs in CI, on main and every night. Look at it after changing `windows/` or its guide.
- Check the app itself before calling a step done, then tick it in the roadmap.
- After each feature, say briefly what was built, what I should look at, and any decision or tradeoff worth knowing. No tutorials unless I ask.
- Label confidence (high / medium / low) when a choice is uncertain.
- Challenge my decisions when something looks wrong.
- Commit only when I say so, directly on main.

## Rules
- Follow the OWASP Top 10: go through the checklist in docs/design/security.md before a feature is done.
- Every feature with logic ships with tests in the same step, following docs/design/testing.md.
- Each step creates only the files, projects, packages, tables and components it uses. Anything for later waits for the step that first uses it.
- Vertical slices with light CQRS (D14): one query or command handler per action, called directly by the page. No mediator. A feature may call another feature's handlers, but never copies its logic. Follow "Code rules" in docs/design/architecture.md.
- Data access: LINQ first, then raw SQL, then a Postgres function created in a migration.
- Every path that shows or changes content checks permissions, and each has a test.
- .NET 10 only. No .NET preview features.
- No Node, npm or JavaScript build. Tiptap and htmx are committed files under wwwroot/lib/.
- Our own CSS (tokens.css, base.css, components.css). No Tailwind or daisyUI.
- Reusable markup is a Razor partial or Tag Helper, and every component appears on /styleguide.
- Plain words in the UI: Space, Section, Page.
