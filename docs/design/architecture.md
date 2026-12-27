# Architecture

WikiNatin is a modular monolith with vertical slices: one deployable app, with code grouped by feature instead of by layer.

The install is one app container plus Postgres and the backup (daily when `DAILY_BACKUP=on`), Caddy when HTTPS is on (D18), and ClamAV when uploads are scanned. Without Docker, it installs as a service on Ubuntu Server and Windows Server (D20).

## Project layout

This is the full layout once everything is built. Each project and folder is created in the step that first needs it (see [roadmap.md](../roadmap.md)). Razor Pages live under `Features/` instead of the default `Pages/`, set with `RootDirectory`; the layout and shared partials are in `Features/Shared/`.

```
src/
  WikiNatin.Web/        Razor Pages, htmx partials, startup and DI
    Features/
      Spaces/           list, create, edit, delete
      Pages/            view, edit, revisions
      Sections/         tree, move, reorder
      Permissions/      grants, access checks
      Files/            uploads, images, downloads, limits
      About/            the version
      Audit/            who changed access, who deleted what
      RecycleBin/       deleted items, and bringing them back
      Export/           a zip of HTML or Markdown
      Comments/         on a page
      Templates/        texts to start a new page with
      Tags/             on a page, and all pages with one
      Shortcuts/        favorites, recently viewed, pinned items
      Search/           search box, results, words that mean the same, what people searched for
      Accounts/         setup, sign-in, forgot password, own name, picture and password
      Users/, Roles/    managed by Admin, or a role that can
      Styleguide/       every component, in Development only
      Shared/           layout, components, editor
    Infrastructure/     what belongs to no feature
      Identity/         sign-in cookie, who is signed in, password rules
      Database/         migrations when the app starts, and whether it is ready
      Http/             security headers, public address, error pages
      Mail/             sends an email
    wwwroot/            CSS, scripts, icons, lib/
  WikiNatin.Data/       DbContext
    Content/            spaces, sections, pages, revisions, drafts, files, search
    Access/             users, roles, grants, access checks
    Migrations/         tables and SQL functions
tests/
  install-test.sh       install, upgrade, back up and restore
  install-without-docker-test.sh  the same on a clean Ubuntu, with the commands of the guide
  install-on-windows-test.ps1     the same on Windows Server, only in CI
  WikiNatin.Tests/      unit tests
  WikiNatin.IntegrationTests/   Testcontainers + real Postgres
    Spaces/, Pages/ …   one folder for each feature, named like it
    App/                what is about the whole app: headers, sign-in on every address, UI text
    Setup/              helpers: the app, the database, test users and content
docker/                 Dockerfile, Caddyfile for HTTPS, the scripts that run in the containers (start of the database, backups), and package.sh for a release
linux/, windows/        the service, settings, command and package for a server without Docker
backups/, certs/        empty in Git: the backups, and your own certificate
.config/                dotnet tools, spelling
tools/
  tiptap/               script that packs Tiptap into one file, run only to update it
```

## Slices and CQRS

Each action has its own folder with everything it needs: the page, and a file with its query or command and the handler (D14). What several actions or other features use is in `Shared/`. So every other folder is an action. Every feature has the same names, and only the folders it needs:

```
Features/Sections/
  Create/  View/  Tree/
  Rename/
  Delete/
    Delete.cshtml(.cs)   the page: checks the form, then calls the handler
    CountInside.cs       query: reads, changes nothing
    DeleteSection.cs     command: changes data
  Shared/                what several actions or other features use
    Queries/
      GetSection.cs      reads
    Commands/
      HoldPlace.cs       changes data
    Partials/
      _PathTrail.cshtml  a piece of several pages
      PathTrail.cs       what it needs
    SectionForm.cs       anything else
  SectionServices.cs     registers the handlers
  SectionsText.resx      the UI text
```

- A query or command that only one action uses stays with that action, such as `Delete/DeleteSection.cs`. `Shared/Commands/` also has what only commands share, such as `ChangeAccessResult` and `SpaceSlugSaver`. The main folder of a feature has only the services and the texts. A test checks the folders.
- The folders are only for finding files. All code of a feature is in one namespace, such as `WikiNatin.Web.Features.Sections`. `WikiNatin.Data` has one namespace. The integration tests have one for each folder, so the tests of one feature can be run ([testing.md](testing.md)).
- In `WikiNatin.Data`, a table's class and its configuration stay together.
- Every page writes its full address in `@page`, because the folders would otherwise end up in it.
- `Features/Shared/`, unlike the `Shared/` of a feature, is only for what belongs to no feature: the layout, `Components/` (buttons, fields, icons and so on) and `Editor/`. Markup of a feature stays in that feature, even when other features show it.
- Partials are named with their folder, looked up from `Features/` or `Features/Shared/`, such as `Sections/Shared/Partials/_PathTrail` or `Components/_Pager`.
- Links use the full page name, such as `asp-page="/Sections/Delete/Delete"`. A wrong name gives an empty link instead of an error, so a test checks them all.

- **Queries** never change data, and return small records with only the needed columns, not entities.
- **Commands** change data and return only what the page needs next, such as the new id.
- **Pages** hold no database code. They call the handler directly.
- **Between features:** a feature may call another feature's handlers, but never copies its logic or uses its other classes, except the small records that go in and out of a handler or a partial. A test checks what the classes get. Three small helpers without a database are also used by others: `NoAccessException`, `OpenSections` (reads the cookie of the sidebar) and `UploadErrors` (the text for a refused file). The home page, for example, calls `ListFavoritesHandler`. If a feature ever has to be separated, its handlers are the place to cut.

There is no mediator: it would add a hop without removing code. There is also no second database for reads, because one Postgres is enough at wiki scale. Add a mediator only if the same extra step, such as logging, starts repeating in every handler.

## Code rules

Readable:

- One class per file, named after what it does. The small records and enums of a handler are in its file. `Program.cs` only lists what the app uses.
- A page's code stays in the folder of its action, and moves to `Shared/` of the feature when a second action or another feature needs it, not before.
- `Infrastructure/` holds what belongs to no feature, in a folder for each subject. Like in a feature, the folders are not in the namespace. The home and error pages are directly in `Features/`.
- The version number is in `Directory.Build.props`. The build adds the commit.
- Comments say why, not what. Each feature keeps its UI text in its folder, such as `Features/Pages/PagesText.resx`, and names start with the feature (`Pages.New`). Text used by several features is in `Features/Shared/AppText.resx`.
- `.editorconfig` sets the code style, and CI fails when the code doesn't follow it.

Scalable:

- Every list that can grow is paged in SQL, and only the needed columns are loaded.
- No query inside a loop. Every column used to search, filter or sort a big table has an index.
- Reads use `AsNoTracking` or a projection. All database calls are async and pass the cancellation token.
- No data kept only in the app's memory, so a second copy of the app can run next to the first.
- Slow work goes to the background, never inside a page request.

## Background work

`FileCleanUpWorker` deletes files that were never saved in a page and pictures no space or person has, once a day (F-75). `RecycleBinWorker` deletes what expired in the recycle bin, also once a day (F-113).

`ResetLinkWorker` emails the links for a forgotten password (F-116), with MailKit. What waits for it, and how many links someone got, is only in memory: after a restart people ask again, and a second copy of the app counts on its own.

Emails that must not get lost, such as notifications, will wait in a table in Postgres instead. That avoids adding Redis or a message broker, so the install needs no more containers.

## Tech stack

WikiNatin runs on .NET 10 with Razor Pages, PostgreSQL and EF Core.

| Layer | Choice | Why |
| --- | --- | --- |
| Runtime | .NET 10 (LTS, C# 14) | Every package we need already supports it; supported until Nov 2028. One planned upgrade to .NET 12 LTS after it ships in Nov 2027 |
| Web | ASP.NET Core Razor Pages + htmx | Server-rendered like BookStack; htmx (one file kept in the repo) for partial updates such as the sidebar tree |
| Database | PostgreSQL 18 (image `postgres:18-trixie`), or 16 and newer without Docker | One database for pages and search |
| Data access | EF Core (Npgsql) + raw SQL + Postgres functions where needed | See the rule below |
| Migrations | EF Core migrations | Schema and SQL functions versioned together |
| Editor | Tiptap (pre-bundled ES module committed to `wwwroot/lib/`), stored as sanitized HTML | Rich editing without building an editor, and without a JavaScript build |
| Styling | Our own CSS in three files: tokens, base, components | No Node or build step; see [ui.md](ui.md) |
| Auth | ASP.NET Core Identity (local accounts), OIDC later | Built-in accounts first; company sign-in later |
| UI text | ASP.NET Core localization (.resx), English first | One file per feature; a Tagalog UI later means one more file next to each, such as `PagesText.tl.resx` |
| Keyword search | Postgres full-text search + pg\_trgm | Handles Taglish, misspellings and short forms; see [search.md](search.md) |
| Deployment | Docker Compose: app + Postgres, with volumes, and optionally Caddy for HTTPS and ClamAV for uploads | One-server install |
| Tests | xUnit + `WebApplicationFactory` + Testcontainers (real Postgres) | Permissions and SQL must be tested against the real database; see [testing.md](testing.md) |

### Rule for complex queries

EF Core is the default, with Postgres functions (stored procedures) when queries get too complicated. They keep logic out of C#, which makes them harder to debug, test and review. Use this order:

1. LINQ through EF Core.
2. Raw SQL called from C# (`FromSql`, `SqlQuery`) when LINQ can't express it, such as recursive tree queries.
3. A Postgres function only when the same logic must run inside the database from several places. The permission check is one, since page views and search both need it. The other is filling the search tables: a trigger does it, so no way to save a page can forget it.

Every function is created in an EF migration (`migrationBuilder.Sql`), so it is versioned with the schema and runs in the test database.

## Data model

Spaces get their own table, and sections and pages share one `nodes` table that forms the tree.

| Table | Key columns | Purpose |
| --- | --- | --- |
| spaces | id, name, slug, description, picture\_id, created\_at, created\_by\_id (empty for content from before accounts, D5), deleted\_at | Top-level containers |
| nodes | id, space\_id, parent\_id (null = top level), kind (section or page), title, position, is\_private, created\_at, created\_by\_id, deleted\_at | The tree of sections and pages. `position` is the order people gave, with sections and pages mixed |
| page\_revisions | id, node\_id, number (unique per node), title, html, plain\_text, author\_id (empty for versions from before accounts, D5), created\_at | Every saved version of a page. The highest number is the current one |
| files | id, name, storage\_key, content\_type, size, created\_at, created\_by\_id | Uploaded files. The content is on disk, not in the database |
| page\_files | node\_id, file\_id, is\_in\_text, added\_at, added\_by\_id, deleted\_at | Which pages have a file (D17) |
| file\_limits | id, max\_megabytes, max\_files, types | One row: the upload limits an Admin sets |
| users | name, email, picture\_id, must\_change\_password, disabled\_at | People who can sign in; this is Identity's own table with our columns |
| roles, user\_roles | role name; user and role pairs | Groups of users; these are Identity's own tables |
| grants | id, space\_id or node\_id, role\_id, level (1 view, 2 edit, 3 manage) | Who can access what (see [permissions.md](permissions.md)) |
| tags | id, name, key (the name in lowercase, unique) | Each tag once (F-112) |
| page\_tags | node\_id, tag\_id | Which pages have a tag |
| page\_search | node\_id, search\_vector (title weighted above tags, and tags above body) | Full-text index, one row per current page (M7) |
| search\_words | word, letters (without hyphens) | Every distinct word in page text, for misspelling expansion (see [search.md](search.md)) |
| spelling\_variants | id, words | Groups of words that mean the same, for short forms trigrams can't link (F-66) |

### Tree storage

An adjacency list, meaning each node stores its `parent_id`. Moving a section within its space is a one-row update (to another space, everything in it is updated), and reading a subtree uses a recursive CTE in raw SQL. This handles thousands of pages easily (high confidence). The alternatives are closure tables and Postgres `ltree`. They make reads faster but moves harder, which isn't worth it at wiki scale.

### Soft delete

`deleted_at` instead of real deletes, so the recycle bin can bring things back (F-113). What is deleted together gets the same time, which is how the bin knows what belongs together, so always set it in one step. Every query must filter it out, so set an EF global query filter on day one.

### Page text twice

Each revision stores the sanitized HTML for display and the plain text for search. The plain text is extracted once on save, not on every search.

### Page URLs

`/pages/{id}/{slug}` (D6). The id finds the page; the slug is made from the title when a link is shown, not stored, so renaming never breaks a link.

## Saving pages and uploads

Pages are written in Tiptap and saved as sanitized HTML with a plain-text copy.

### Saving a page

1. The browser posts Tiptap's HTML, plus the revision number the editor started from.
2. If the page has a newer revision, the save is refused and the user keeps their text (edit conflict, F-18). Once told, they can save again on top of it; the other version stays in the history.
3. The server sanitizes the HTML with an allowlist (the HtmlSanitizer library). Never trust the editor's output, since anyone can post raw HTML.
4. The server extracts plain text, then writes a new `page_revisions` row with the next number, which makes it the current one.
5. The database updates the search index of the page (`fill_page_search`). It also adds the new words of the page to `search_words`, for misspellings.

### Uploads

Images and attachments go to a Docker volume, or the folder of `FILES_FOLDER`, and are served through a page handler that checks permissions first. The rules are in [security.md, Uploads](security.md#uploads). Files are kept while any revision uses them (D8). SVG and HTML are downloaded as files, never shown inline.
