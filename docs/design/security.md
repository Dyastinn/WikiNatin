# Security

Every feature is checked against the OWASP Top 10 (2025) before it is done. This table says how each risk is handled here.

| Risk | What we do | Status |
| --- | --- | --- |
| A01 Broken access control | One shared permission check on every read and change ([permissions.md](permissions.md)); hidden content returns 404 | Every page needs signing in, also new ones (fallback policy, tested on every address). Who may see what: done, tested on every address about content. Who may change what: done, tested on every form |
| A02 Security misconfiguration | Strict Content Security Policy and other headers on every response; links use only the address in `PUBLIC_ADDRESS`; `/styleguide` and error details in Development only; the app container doesn't run as root and can write only its files; every container has only the rights it needs (`compose.yaml`); without HTTPS only the server itself can reach the app | Done. With HTTPS (`PUBLIC_ADDRESS`), every cookie is only for HTTPS |
| A03 Software supply chain failures | Few packages, with fixed versions; the build fails on a known weakness in a NuGet package; weekly Dependabot updates; script files are committed with their version; GitHub Actions are fixed to an exact commit | Done |
| A04 Cryptographic failures | Passwords hashed by ASP.NET Core Identity, never our own code; HTTPS built in with Caddy (D18); no secrets in Git | Done |
| A05 Injection | LINQ or SQL parameters, never SQL built from text; Razor encodes output; page HTML goes through an allowlist | Done, checked again for each feature |
| A06 Insecure design | Permissions, limits and bad input are planned per feature; long lists are paged | Ongoing |
| A07 Authentication failures | Lockout after failed attempts; at most 20 wrong tries in 5 minutes from one address (`AddressLimit`), also for the forms of a forgotten password; disabling a user ends their session; sign-in keys survive updates; the company login is the package of ASP.NET Core, with a code, PKCE, and an answer that only counts in the browser that asked (D23); a Windows account that IIS vouches for only counts on its own page (D24) | Done. A forgotten password follows the OWASP rules for it ([features.md](../features.md#accounts)). Many guesses at the same moment can get a few extra tries before the lock |
| A08 Software or data integrity failures | Antiforgery token on every form; every page save is a new revision; downloaded files are checked against their official checksum | Ongoing |
| A09 Security logging and alerting failures | Log sign-ins, failures, permission changes and deletes, without passwords or page text; Admin also has an audit log in the app that nobody can change there | Done. See [Errors and logs](#errors-and-logs). Alerting is up to who runs the server |
| A10 Mishandling of exceptional conditions | Errors never show technical details; a failed check refuses access; changes save completely or not at all | Ongoing |

## Uploads

From the OWASP File Upload rules. Every way to upload goes through `StoreFileHandler`.

| Rule | How |
| --- | --- |
| Only who may | Edit on the page to add or delete, view to download, checked on every request |
| Images in a text | Only our own files. Saving leaves out an image the person can't open |
| Files not saved in a page yet | Only their uploader can open them, and after 7 days they are deleted |
| New attachments | Only a file the person who saves uploaded, and that is on no page yet. So sending the number of a hidden file never opens it |
| Only needed types | A list of allowed endings that only an Admin changes, in Settings; the last ending counts, so `plan.pdf.exe` is an exe |
| Don't believe the browser | We choose the content type, and check how the content starts |
| Images are saved again | Removes hidden details, such as where a photo was taken, and anything behind the image. GIFs are copied block by block, so they keep moving. Images above 60 million pixels are refused before they are opened |
| Random names | On disk a file has a random name. The name people see is cleaned and never used as a path |
| Outside the web folder | In a Docker volume or the folder of `FILES_FOLDER`, readable only by the app, not runnable |
| Limits | 20 MB and 100 files on a page to start with; an Admin changes both in Settings. `MAX_FILE_MEGABYTES` in `.env` is the highest size an Admin can choose, and bigger requests are cut off while they arrive. Someone who isn't signed in can send 64 KB (`SignedOutLimit`). One person can have 1 GB that is on no page |
| Safe download | Always as an attachment, with `nosniff`, a sandbox, and never kept by the browser |
| Virus scan | Optional, because it needs a server with 4 GB of memory: ClamAV checks every upload before anything else opens it. Without an answer from it, the file is refused. Without the scanner, PDFs and Office files can still hold something harmful |

## Crawlers

Search engines and AI crawlers can't read the wiki, because every page, image and attachment needs signing in. That is tested on every address (`SignInRequiredTests`). They only reach the pages for signing in and our own style and script files. `robots.txt` and the `X-Robots-Tag` header also ask them to stay away and to keep nothing, but a crawler can ignore both. So a page that is open without signing in must never show anything from the wiki.

## Errors and logs

- `Features/Error.cshtml` is shown for every answer that says no without content of its own (404, 403, 400) and for every failure (500). The status code stays. A hidden page gives exactly the same page as one that doesn't exist.
- A failure shows only an error number. The log has the same number, with the page, item and user. In Development, .NET shows the details instead.
- The log goes to the console: `docker compose logs app`. Times are UTC. With `LOG_FORMAT=json` in `.env`, each event is one line of JSON, for programs that collect logs.
- Log ids, never names, emails, passwords, page text or addresses. An address can hold anything someone types.
- The version and commit are in Settings, About, only for who manages users, so others can't look up what is wrong with that version. That a newer one is out is only for Admins.
- The app itself contacts GitHub once a day for the newest version number (D25), at a fixed address. Otherwise only what you set up: the mail server, the company login and the virus scanner.

## Checklist for each feature

- [ ] Every address and form checks who may use it, on the server.
- [ ] Bad, empty, very long and unexpected input is refused, with a test.
- [ ] Text from people is shown as text. Any use of `Html.Raw` is sanitized first and has a test.
- [ ] SQL uses parameters.
- [ ] Every change is a POST with an antiforgery token.
- [ ] Uploads follow every rule under Uploads.
- [ ] New packages and files come from the official source, with a fixed version.
- [ ] Errors and logs show no secrets.
- [ ] A change in access, people or settings, a delete and an export are in the audit log (`RecordAuditHandler`).
