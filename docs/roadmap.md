# Roadmap: every step

All planned steps in build order, one line each. Tick a step when its tests and all earlier tests pass.

This is the only list of steps. It's an overview, so later steps may be split, merged or reordered as we learn.

Each step creates only the files, projects, packages, tables and components it uses. Where a line says "Creates", that is the first step that needs them.

The question log (F-89) starts now and is finished in milestone 8.

## Milestone 0: RAG learning spike (optional)

Learning, not a feature, so it has no step number. A throwaway console app in a folder outside this repo that chunks, embeds and searches a few text files with Ollama and pgvector. It can wait until milestone 9.

- Done when: you can explain chunking, embeddings, vector search and prompting without notes.

## Milestone 1: Skeleton

Features: [m1-skeleton.md](features/m1-skeleton.md)

- [x] **01 Empty web app**: one project builds, and the browser shows "Hello World!".
- [x] **02 First test**: `dotnet test` checks that the home page answers. Creates the solution, `WikiNatin.IntegrationTests` and `Directory.Build.props`.
- [x] **03 Razor Pages: layout and home page** (F-01): the home page shows the name and tagline in the shared layout. Creates `tokens.css` and `base.css`.
- [x] **04 Resource files and Content Security Policy** (F-08, F-09): UI text comes from `.resx`, and the browser console shows no policy errors.
- [x] **05 Styleguide** (F-02): `/styleguide` shows the first two components, panel and alert, in Development only. Creates `components.css` and adds the Inter font.
- [x] **06 Docker Compose** (F-03, F-04): `docker compose up` starts the app and Postgres, and the data survives a restart.
- [x] **07 EF Core migrations** (F-05, F-06): the `spaces` table exists, and the home page and `/health` report the database status. Creates `WikiNatin.Data`.
- [x] **08 Testcontainers** (tests of F-05, F-06): tests start a real Postgres and apply the migrations.
- [x] **09 CI** (F-07): every pull request and every push to main builds the app and runs all tests. Creates `global.json`, `LICENSE` and a short `README.md`.

## Milestone 2: Spaces and pages

Features: [m2-spaces-and-pages.md](features/m2-spaces-and-pages.md)

Built as working features: **Spaces** (steps 11 and 12) first, then **Pages** (steps 10, 13 and 14), then the rest one by one.

- [x] **10 Tiptap bundle check** (F-14, first part): in a throwaway folder outside the repo, Tiptap runs from one file under our Content Security Policy (checked by hand). Nothing is committed yet.
- [x] **11 List and create spaces** (F-10, F-11): you can create a space and see it on the home page. Creates `WikiNatin.Tests`, and the button and text field components.
- [x] **12 Edit and delete spaces** (F-12, F-13): you can rename a space, and a deleted one disappears.
- [x] **13 Sanitizer and plain text** (F-17, F-21): unit tests prove dangerous HTML is removed and plain text is extracted.
- [x] **14 Create and view a page** (F-14, F-15): you can write a page in Tiptap and open it at its own address. Adds the Tiptap file.
- [x] **15 Edit a page with revisions** (F-16): each save makes a new revision.
- [x] **16 Edit conflict warning** (F-18): a second person saving over your change is stopped and keeps their text.
- [x] **16a Better editor** (F-22): writing a page fills the content area, with tables, callouts, a link box and full screen. You are warned before leaving unsaved text.
- [x] **17 Revision history and restore** (F-19): you can open an old revision and bring it back.
- [x] **18 Delete a page** (F-20): a deleted page returns 404 everywhere.

## Milestone 3: Sections tree

Features: [m3-sections-tree.md](features/m3-sections-tree.md)

- [x] **19 Create sections and pages inside them** (F-30, F-32): sections nest, and pages live inside them.
- [x] **20 Section page and breadcrumbs** (F-34, F-35): you can see where a page is and what a section contains (first recursive query).
- [x] **21 Sidebar tree with htmx** (F-33): sections expand in the sidebar without reloading the page. Adds htmx and the side nav component.
- [x] **22 Rename and delete sections** (F-31): deleting warns how many pages go with it.
- [x] **23 Reorder** (F-36): you can drag pages and sections into any order, and add new ones below another.
- [x] **23a Arrange button** (F-35, F-36): dragging and the row menu only show after pressing Arrange, and each row says more about its page or section.
- [x] **24 Move within a space** (F-37): you can move a page or section to another section, from its menu or by dragging it to the sidebar.

## Milestone 4: Accounts and roles

Features: [m4-accounts-and-roles.md](features/m4-accounts-and-roles.md)

- [x] **25 Identity tables and first-run setup** (F-40): a new install asks you to create the Admin account.
- [x] **26 Sign in, sign out and lockout** (F-41): you can sign in and out, and five wrong passwords lock the account.
- [x] **27 Sign-in required everywhere** (F-42): signed-out visitors are sent to sign-in.
- [x] **28 User admin** (F-43): Admin can create, edit and disable users.
- [x] **29 Passwords** (F-44): temporary passwords must be changed at first sign-in.
- [x] **30 Roles** (F-45): Admin can create roles and put users in them.
- [x] **31 Authorship** (F-46): pages and space cards show who last edited them, with their initial on a color.
- [x] **31a Drafts** (F-23): your text is saved by itself while you write.

## Milestone 5: Permissions

Features: [m5-permissions.md](features/m5-permissions.md)

- [x] **32 Access check and test matrix** (F-50, F-56): database tests prove who can do what on a fixed tree.
- [x] **33 Giving access** (F-51, F-58): you can give a role access on a space, section or page, and make a section or page private.
- [x] **33a The page of a role** (F-51, F-45): you choose in one table what a role can open, and whether it can create spaces and manage users.
- [x] **34 Enforce on pages that show content** (F-53, F-54): users see only what they were granted; the rest returns 404. Only Admin and roles that can create spaces do that.
- [x] **35 Enforce on changes** (F-54): users can change only what their level allows, drafts included.
- [x] **36 Way in to a granted section** (F-57): someone with access to one section can reach it from the home page. Deleting something leads to a place they can open.
- [x] **37 "Who can see this" panel** (F-52): you can see who has access and where it comes from.
- [x] **38 Moving between spaces** (F-55): a move warns who will gain or lose access.
- [x] **38a Actions on the right**: what you can do on a page is in one panel, right of the content.
- [x] **38b Copy** (F-59): you can copy a section or page to any place you can edit.

## Milestone 6: Uploads

Features: [m6-uploads.md](features/m6-uploads.md)

- [x] **39 Store files, with limits** (F-73): files are saved, and ones too big or of a blocked type are refused.
- [x] **40 Protected downloads and safe serving** (F-72, F-74): only people who can view the page can open its files.
- [x] **41 Attachments** (F-71): you can attach, download and delete files on a page.
- [x] **42 Images in the editor** (F-70): you can paste or drop an image into a page.
- [x] **42a Space pictures** (F-76): you can give a space a picture. Without one it keeps its color.
- [x] **42b Profile pictures** (F-77): you can give yourself a picture in Account settings. Without one you keep your initial on a color.
- [x] **43 Keeping files** (F-75): old revisions still show their images, and images that were uploaded but never saved in a page are cleaned up.

## Milestone 7: Keyword search

Features: [m7-keyword-search.md](features/m7-keyword-search.md)

- [x] **44 Full-text index and ranking** (F-61): database tests find pages, with title matches first.
- [x] **45 Permission filter** (F-65): hidden pages never appear in results or counts.
- [x] **46 Search box and results page** (F-60): you can search from the header.
- [x] **47 Safe highlighted snippets** (F-63): matches are highlighted, and HTML in a page is shown as text.
- [x] **48 Search in one space** (F-64): a search inside a space stays there unless you widen it.
- [x] **49 Misspellings** (F-62): "pano" finds "paano", and the other way around. "rout" finds "router".
- [x] **50 Spelling variants** (F-66): Admin can link short forms, such as "d" and "hindi".

## Milestone 8: v1 release

Features: [m8-v1-release.md](features/m8-v1-release.md)

- [x] **51 Error pages, logs and version** (F-85, F-87): errors are friendly, and the footer shows the version.
- [x] **52 Security baseline** (F-86): tests prove headers, cookies and form protection are in place.
- [x] **53 Backup and restore** (F-80, F-81): a backup restores onto a clean machine.
- [x] **54 Upgrade** (F-82): a new image updates an existing install and keeps its data.
- [x] **55 Install guide and README** (F-83, F-84): someone else can install WikiNatin by following the guide.
- [ ] **56 Finish the question log** (F-89): at least 30 anonymized questions are committed.
- [ ] **57 First real content** (F-88): the first team is using WikiNatin, and **v1 ships**.

## Milestone 9: AI search (v1.1)

Features: [m9-ai-search.md](features/m9-ai-search.md)

A draft: review it after v1 ships, before starting.

- [ ] **58 AI project, settings and AI off** (F-90, F-98): Admin can choose a model, and without one everything works as before. Creates `WikiNatin.Ai`.
- [ ] **59 Chunking** (F-91, first part): unit tests prove pages are split into sensible chunks.
- [ ] **60 Indexing worker** (F-91): saving a page updates its chunks in the background.
- [ ] **61 Index status and reindex** (F-92): Admin can see failed jobs and reindex everything.
- [ ] **62 Permission-safe vector search** (F-94): database tests find pages by meaning, only among those the user can view.
- [ ] **63 Hybrid ranking** (F-95): vector and keyword results are merged into one list.
- [ ] **64 Eval set in CI** (F-97): CI fails if search quality drops.
- [ ] **65 Ask page** (F-93, F-96): you can ask a question and get an answer with sources, or "No page covers this yet".

## Milestone 10: everyday use

Features: [m10-everyday-use.md](features/m10-everyday-use.md). Built before milestone 9.

- [x] **66 Favorites and recently viewed** (F-100): the home page leads back to what you use.
- [x] **67 Page templates** (F-101): a new page can start from a text that an Admin saved.
- [x] **68 Comments** (F-102): people can say something about a page.
- [x] **69 Export** (F-103): a page, section or space becomes a zip of HTML or Markdown.
- [x] **70 Virus scan** (F-104): ClamAV can check every upload.
- [x] **71 Search record** (F-105): Admin sees what people search for and don't find.
- [x] **72 Audit log** (F-106): Admin sees who changed access and who deleted what.
- [x] **73 Dark mode** (F-107): the wiki follows the device, or what the person chose.
- [x] **74 Export to PDF** (F-108): a page, section or space downloads as one PDF.

## Later (after v1)

Not ordered yet; each becomes a milestone file with full features when it's chosen. New ideas go here, never into the current milestone.

- OIDC sign-in (company accounts)
- Tagalog UI
- Revision diffs
- Recycle bin: restore soft-deleted items, purge old files
- Tags
- Email: password reset, notifications, watching a page
- Links between pages, with backlinks
- Public spaces readable without sign-in
- Import from BookStack
- REST API with tokens
