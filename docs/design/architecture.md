# Architecture

WikiNatin is a modular monolith with vertical slices: one deployable app, with code grouped by feature instead of by layer.

The install is one app container plus Postgres. AI models are optional: without a model configured, the AI module stays off and everything else still works.

## Project layout

This is the full layout once everything is built. Each project and folder is created in the step that first needs it (see [roadmap.md](../roadmap.md)).

```
src/
  WikiNatin.Web/        Razor Pages, htmx partials, startup and DI
    Features/
      Spaces/           list, create, edit, delete
      Pages/            view, edit, revisions
      Sections/         tree, move, reorder
      Permissions/      grants, access checks
      Search/           keyword search
      Ask/              AI search UI (optional module)
      Accounts/         sign-in, users, roles
  WikiNatin.Data/       DbContext, entities, migrations, SQL functions
  WikiNatin.Ai/         chunking, embeddings, retrieval, indexing worker (created in M9)
tests/
  WikiNatin.Tests/      unit tests
  WikiNatin.IntegrationTests/   Testcontainers + real Postgres
```

## No mediator

In Razor Pages, each PageModel already acts as the handler for its page. A mediator would add a second hop without removing any code. Put shared logic in plain injected classes (for example `PermissionService`), and add a mediator only if cross-cutting pipelines (validation, logging) start repeating. This is a style call; revisit it if pipelines start repeating.

## Background work

AI indexing (and later email) runs as a hosted `BackgroundService` reading a `jobs` table in Postgres. That avoids adding Redis or a message broker, so the install stays at two containers.
