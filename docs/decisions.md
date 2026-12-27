# Decisions

Confirmed Dec 16, 2026; D13 to D17 added Dec 22, 2026; D18 and D19 added Dec 23, 2026; D20 added Dec 24, 2026, and changed Dec 27, 2026. Features depend on these answers; changing one means updating every file that uses it.

## Product decisions

| # | Question | Answer | Confidence |
| --- | --- | --- | --- |
| D1 | Who sees everything? | A built-in **Admin** role skips grant checks. The first account, made at setup, is Admin. | High |
| D2 | What do the levels mean? | **view** reads; **edit** = view + create, edit and reorder inside; **manage** = edit + delete, move and change grants. | High |
| D3 | Who may move content? | **manage** on the item and on the destination, because a move can widen who sees it. | High |
| D4 | Grants go to roles or users? | Roles only. To share with one person, give them a role. | Medium-high |
| D5 | `author_id` and `created_by_id` before accounts exist (M2–M3)? | Nullable. An author is shown as "Unknown". They are filled in, and get a foreign key to users, in M4. | High |
| D6 | Page URLs? | `/pages/{id}/{slug}`. The slug is cosmetic, so renaming never breaks a link and no redirect table is needed. Inside pages, links show their text, not the address. | High |
| D7 | How does search handle misspellings ("pano" for "paano")? | People misspell and shorten words both in pages and in searches. Trigram matching on titles, plus a word list built from all page text: each search word is expanded to similar words from that list, then searched with full-text search, so body text is covered too. Short forms trigrams can't link ("d" for "hindi") go in an Admin-editable spelling variants list. | High (approach), medium (thresholds, tuned with the Search log, F-105) |
| D8 | Uploads when a page changes or is deleted? | Kept while any revision uses them; soft-deleted with their page, and really deleted after the page expires in the recycle bin. | Medium-high |
| D9 | Anonymous (signed-out) reading? | Off in v1. Every page needs sign-in. | High |
| D10 | Database migrations on upgrade? | The app applies pending migrations at startup, so an upgrade is "pull the new image, restart". | Medium |
| D11 | Who can see `/styleguide`? | Development environment only. | High |
| D12 | What language is the content in? | Mostly Taglish, with misspellings and short forms. The Search log shows what people really type (F-105). | High |
| D13 | What does someone see above a section or page they were given, if they can't view its parents? | The names of its ancestors only, as plain labels that aren't links, in the home page list, sidebar and breadcrumbs. Opening an ancestor still returns 404, and nothing else inside it is shown. Without this, a section-only grant has no way in. | High |
| D14 | How is feature code organized? | Vertical slices with light CQRS: each action has its own folder, and a file with a **query** (reads) or a **command** (writes) and its handler. Pages call handlers directly, without a mediator, and both sides use the same database. | High |
| D15 | Can a section be private inside a space others can view? | Yes, a section or page can be **private**: access from above stops there, and only grants on it or inside it count. Admin still sees it. There are no "deny" rules, so who can see something stays easy to answer: look up from the item until the first private one. | High |
| D16 | Can someone who isn't Admin manage users? | Yes, through a role with "Manage users and roles". Only Admin can change that role, who is in it, and what any role can open. | Medium-high |
| D17 | Which page does an uploaded file belong to? | To every page that has it (`page_files`), stored once. Who can view one of them can open it. Other wikis tie a file to the page it was uploaded to, and then images break in a copy or when the original is deleted. | Medium-high |
| D18 | Who does the HTTPS? | Caddy, as an optional third container (`COMPOSE_PROFILES=https`), because installing a proxy by hand was the hardest step. Without it, the app is open only to its own machine, so nobody shares a wiki without HTTPS by accident. Your own proxy still works. | Medium-high |
| D19 | Will there be AI search? | No, not in the near future. Keyword search does the work (D7). The plan for it was removed, so F-90 to F-98 and steps 58 to 65 are not used again. The database is plain Postgres, without pgvector. | High |
| D20 | On which systems can it be installed? | On every one with Docker: Linux, Windows and macOS, with the same commands. Also without Docker, on Ubuntu Server ([install-without-docker.md](install-without-docker.md)) and Windows Server ([install-on-windows.md](install-on-windows.md)), because some companies don't allow Docker. That is the second choice: there, HTTPS is the job of who installs it. No other systems, because each one needs its own guide and test. In Docker, whatever runs on the machine itself is `docker compose`, `curl` or `tar`, and scripts run in a container. The database makes its own password, and the daily backup, when it is on, runs in a container, because `cron` and bash are not on Windows. Each release has a ready-made image on GitHub (ghcr.io), for Intel and ARM, and a small package with `compose.yaml` and its settings, so nobody needs Git or has to build. The repository itself still builds the image. For a team, a Linux server is still the advice: Docker Desktop needs someone signed in. | High |

## Project decisions

- **Runtime:** .NET 10 (LTS); one planned upgrade to .NET 12 (LTS) after Nov 2027. .NET is final for WikiNatin.
- **Front end:** no Node or JavaScript build; our own CSS, not Bootstrap, Tailwind or daisyUI. See [design/ui.md](design/ui.md).
- **Permissions** stay allow-only, with private sections and pages as the one way to stop access from above (D15).
- **License:** MIT, for the widest adoption. Anyone may sell a closed copy, which is accepted.
- **Name:** no GitHub repository or user and no NuGet package uses WikiNatin as of Dec 16, 2026. Domains are not checked yet.

## Still open

- [ ] Check the first install's server RAM.
- [ ] Check the domains before announcing the name.
