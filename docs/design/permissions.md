# Permissions

Access is allow-only and inherited: a grant on a space or section reaches everything below it, and a lower grant can only add people, never remove them. Grants go to roles only (D4).

## Who can do what

D2:

| Action | Needs |
| --- | --- |
| See a space, section, page, its revisions and attachments | view |
| Create, edit and reorder pages and sections inside; upload | edit |
| Delete, move (on item and destination, D3), change grants | manage |
| Create spaces, manage users and roles | Admin |

Admin skips every check (D1).

## How a check works

A user can act on a node if any of their roles has a grant of the required level on that node or on any ancestor up to its space. That is one recursive query, which makes it the first candidate for a Postgres function (`can_view(user_id, node_id)` and a set version for lists).

Content a user can't view returns 404, not 403, so its existence and title stay hidden. The one exception is the ancestors of something the user can view (D13, below).

## What this implies

Restriction must start at the top. To let someone see Section A but not Section B, keep the space's audience small and add that person on Section A only. The consequence is that a private subsection inside a widely shared space is impossible, since the parent's audience always comes along. This is accepted for v1. The usual workaround is a separate restricted space. Adding "restrict" grants later would change every query.

## Showing the way to a granted section

If a user can view Section A but not its space, the names of A's ancestors are shown as plain labels, not links, in the home page list, sidebar and breadcrumbs (D13). Only the names are shown: opening an ancestor returns 404, and its description and other children stay hidden. So don't put anything private in the name of a space or section that has grants below it.

## Every place that must check access

Showing content (needs view):

- Space, section and page views
- The home page list, sidebar tree, breadcrumbs and any other listing
- Keyword search results and their snippets
- AI search retrieval, before ranking, not after
- Image and attachment downloads (served through the app, never as static files)
- Revision history and old revisions

Changing content (needs the level in "Who can do what"), checked on the server when the request is handled, not only by hiding the button:

- Create, edit and reorder pages and sections; restore a revision; edit a space
- Upload and delete files
- Delete a space, section or page
- Move, checked on the item and on the destination (D3)
- Add, change and remove grants

A change to something the user can't view returns 404. If they can view it but lack the level, it returns 403.

## Testing

A fixed test tree (space, two sibling sections, a subsection, pages) and a table of user, node and expected result, run against real Postgres. Every listed entry point gets a test that a user without access sees nothing, including the page title, except ancestor names under D13. Every listed change gets a test that a user one level short is refused and nothing is saved.
