# Security

Every feature is checked against the OWASP Top 10 (2025) before it is done. This table says how each risk is handled here.

| Risk | What we do | Status |
| --- | --- | --- |
| A01 Broken access control | One shared permission check on every read and change ([permissions.md](permissions.md)); hidden content returns 404 | Every page needs signing in, also new ones (fallback policy, tested on every address). Who may see what: done, tested on every address about content. Who may change what: done, tested on every form |
| A02 Security misconfiguration | Strict Content Security Policy and other headers on every response; `/styleguide` and error details in Development only; the app container doesn't run as root | Done. HTTPS and secure cookies: M4 and M8 |
| A03 Software supply chain failures | Few packages, with fixed versions; the build fails on a known weakness in a NuGet package; weekly Dependabot updates; script files are committed with their version | Done |
| A04 Cryptographic failures | Passwords hashed by ASP.NET Core Identity, never our own code; HTTPS in the install guide; no secrets in Git | M4, M8 |
| A05 Injection | LINQ or SQL parameters, never SQL built from text; Razor encodes output; page HTML goes through an allowlist | Done for Spaces and Pages |
| A06 Insecure design | Permissions, limits and bad input are planned per feature; long lists are paged | Ongoing |
| A07 Authentication failures | Lockout after failed attempts; disabling a user ends their session; sign-in keys survive updates | M4 |
| A08 Software or data integrity failures | Antiforgery token on every form; every page save is a new revision; downloaded files are checked against their official checksum | Ongoing |
| A09 Security logging and alerting failures | Log sign-ins, failures, permission changes and deletes, without passwords or page text | M4, M5 |
| A10 Mishandling of exceptional conditions | Errors never show technical details; a failed check refuses access; changes save completely or not at all | Ongoing |

## Checklist for each feature

- [ ] Every address and form checks who may use it, on the server (from M5).
- [ ] Bad, empty, very long and unexpected input is refused, with a test.
- [ ] Text from people is shown as text. Any use of `Html.Raw` is sanitized first and has a test.
- [ ] SQL uses parameters.
- [ ] Every change is a POST with an antiforgery token.
- [ ] New packages and files come from the official source, with a fixed version.
- [ ] Errors and logs show no secrets.
