# Decisions

Why WikiNatin is the way it is. The code and the other documents refer to the numbers, so a number never changes. The missing ones no longer matter. When a decision changes, update every file that depends on it.

| # | Question | Answer | Confidence |
| --- | --- | --- | --- |
| D1 | Who sees everything? | A built-in **Admin** role skips grant checks. The first account, made at setup, is Admin. | High |
| D2 | What do the levels mean? | **view** reads; **edit** = view + create, edit and reorder inside; **manage** = edit + delete, move and change grants. | High |
| D3 | Who may move content? | **manage** on the item and on the destination, because a move can widen who sees it. | High |
| D4 | Grants go to roles or users? | Roles only. To share with one person, give them a role. | Medium-high |
| D6 | Page URLs? | `/pages/{id}/{slug}`. The slug is cosmetic, so renaming never breaks a link and no redirect table is needed. Inside pages, links show their text, not the address. | High |
| D7 | How does search handle misspellings ("pano" for "paano")? | People misspell and shorten words both in pages and in searches, mostly in Taglish. Every word of a search is also searched as the similar words that pages have ([design/search.md](design/search.md)). Short forms that don't look alike ("d" for "hindi") are in a list that an Admin can edit. | High (approach), medium (how similar) |
| D8 | Uploads when a page changes or is deleted? | Kept while any revision uses them; soft-deleted with their page, and really deleted after the page expires in the recycle bin. | Medium-high |
| D9 | Can someone read without signing in? | No. Every page needs sign-in. | High |
| D10 | How is the database updated? | The app does it when it starts, so an upgrade is "get the new version, restart". Microsoft prefers a script or a separate program, for apps with more than one copy running. WikiNatin has one copy, and whoever installs it shouldn't need a second step. | High |
| D11 | Who can see `/styleguide`? | Development environment only. | High |
| D13 | What does someone see above a section or page they were given, if they can't view its parents? | Only the names of those, as plain labels without a link, in the home page list, the sidebar and the path. Opening one still returns 404, and nothing else in it is shown. Without this, access to only a section has no way in. | High |
| D14 | How is feature code organized? | Vertical slices with light CQRS: each action has its own folder, and a file with a **query** (reads) or a **command** (writes) and its handler. Pages call handlers directly, without a mediator, and both sides use the same database. | High |
| D15 | Can a section be private inside a space others can view? | Yes, a section or page can be **private**: access from above stops there, and only grants on it or inside it count. Admin still sees it. There are no "deny" rules, so who can see something stays easy to answer: look up from the item until the first private one. | High |
| D16 | Can someone who isn't Admin manage users? | Yes, through a role with "Manage users and roles". Only Admin can change that role, who is in it, and what any role can open. | Medium-high |
| D17 | Which page does an uploaded file belong to? | To every page that has it (`page_files`), stored once. Who can view one of them can open it. Other wikis tie a file to the page it was uploaded to, and then images break in a copy or when the original is deleted. | Medium-high |
| D18 | Who does the HTTPS? | Caddy, as an optional container (`COMPOSE_PROFILES=https`), because a proxy is the hardest part to install by hand. Without it, the app is open only to its own machine, so nobody shares a wiki without HTTPS by accident. Your own proxy still works, and in IIS, IIS does it. | Medium-high |
| D19 | Does it use AI? | No. Search works with words (D7), and no text of the wiki is sent anywhere. | High |
| D20 | On which systems can it be installed? | With Docker: Linux, Windows and macOS, with the same commands and a ready-made image. Without Docker: Ubuntu Server ([install-without-docker.md](install-without-docker.md)) and Windows Server ([install-on-windows.md](install-on-windows.md)), there in IIS or as a service, because some companies don't allow Docker. No other systems, because each one needs its own guide and test. For a team, a Linux server is the advice: Docker Desktop needs someone signed in. | High |
| D21 | Which databases does it support? | Only PostgreSQL, on purpose. The access check and the search are functions and triggers in the database, about 30 files have SQL of their own, and every other database would need its own migrations and test runs. An interface around EF Core doesn't change that: EF Core already is that layer, and what differs is the SQL. If companies ask for SQL Server, only the access check and the search get an interface, built together with the second version of them. | High |
| D22 | One app or several services? How many copies? | One app, one copy, one database (a modular monolith). It is enough for one company, with tens of thousands of pages, and one server is what a team can keep running. What the app keeps in memory may be lost at any moment without harm. | High |
| D23 | How does signing in with a company account work? | With OpenID Connect, by the package of ASP.NET Core, so Microsoft, Google and others work by settings alone. An Admin still adds people first, so the wiki decides who comes in and with which roles. The email connects the account the first time, after that only its id. Then the password goes away, except for Admin. After 12 hours the company is asked again, because it doesn't tell the wiki when someone leaves. | High (approach), medium (12 hours) |
| D24 | How do people sign in with Active Directory? | IIS asks Windows who someone is, so the wiki never gets a password of the company. That is why it isn't with LDAP, which would also work on phones and without IIS. An Admin fills in the Windows account of each user, and only its id counts, so it doesn't need an email in Active Directory. The rest is as in D23. | High (approach), medium (each account by hand) |
| D25 | Does it contact the internet by itself, or upgrade itself? | Once a day it asks GitHub for the newest release, and shows Admins a badge, so nobody misses a security fix. GitHub sees the address of the server and nothing from the wiki, and `CHECK_FOR_UPDATES=false` stops it. It never upgrades itself, and has no button for that: the app would need the right to replace its own program, and so would anyone who breaks into it. | High (no button), medium (on from the start) |

## About the project

- **.NET 10** (LTS), and one upgrade to .NET 12 (LTS) after it comes out in November 2027. No preview versions.
- **No Node or JavaScript build,** and our own CSS ([design/ui.md](design/ui.md)).
- **MIT license.** Anyone may use it, also in a closed product.

## Where we differ from Microsoft's advice

| Advice | Here | Why |
| --- | --- | --- |
| Update the database with a script or a bundle | When the app starts | D10 |
| A layer for business rules, apart from the web and the database (Clean Architecture) | Handlers use the database directly | Most rules are about rows and access, so they are in the query. A layer in between would only pass things on. Microsoft also calls this fine for smaller apps |
| Try again by itself when the database doesn't answer | Not turned on | The database is on the same server. Every transaction would need extra code for it |
