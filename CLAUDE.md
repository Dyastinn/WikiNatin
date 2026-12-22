# WikiNatin

Open-source, self-hosted team wiki. .NET 10 (LTS), Razor Pages + htmx, PostgreSQL, EF Core.
## Reading the docs
Read only what the task needs, not the whole docs/ folder.
- docs/PLAN.md: overview, milestones and a table of which file holds what. Start here if unsure.
- The current step is the highest-numbered file in docs/steps/. Its "Milestone" line names the docs/features/m<N>-*.md file to read.
- Each features file starts with "Read with:", listing the docs/design/ files it needs. Read those, not the others.
- docs/roadmap.md: every step in order, and ideas for later.
- docs/decisions.md only when a decision (D1–D13) is referenced or questioned.
- When a decision changes, update docs/decisions.md and every file that depends on it.

## How we work
- I write the code. Explain each new concept before I build it, then review what I wrote.
- Don't write feature code unless I ask. Short snippets that illustrate a concept are fine.
- One step at a time. Stay inside the current step file's scope.
- Label confidence (high / medium / low) and state tradeoffs.
- Challenge my decisions when something looks wrong.

## Teaching
- I'm a beginner in Razor Pages, Docker Compose, EF Core migrations and Testcontainers.
- Teach them one at a time, in that order. Each one must work before we start the next.
- For each: what it is and why we need it, small examples, then check that I understood before I build with it.

## Rules
- Every feature with logic ships with tests in the same step, following docs/design/testing.md. When reviewing, name missing tests.
- Each step creates only the files, projects, packages, tables and components it uses. Anything for later waits for the step that first uses it.
- Vertical slices under Features/. No mediator.
- Data access: LINQ first, then raw SQL, then a Postgres function created in a migration.
- Every path that shows or changes content checks permissions, and each has a test.
- .NET 10 only. No .NET preview features.
- No Node, npm or JavaScript build. Tiptap and htmx are committed files under wwwroot/lib/.
- Our own CSS (tokens.css, base.css, components.css). No Tailwind or daisyUI.
- Reusable markup is a Razor partial or Tag Helper, and every component appears on /styleguide.
- Plain words in the UI: Space, Section, Page.
