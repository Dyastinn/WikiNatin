# Permissions

Access is allow-only and inherited: a grant on a space or section reaches everything below it, and a lower grant can only add people, never remove them. The one exception is a **private** section or page: access from above stops there (D15). Grants go to roles only (D4).

## Who can do what

D2:

| Action | Needs |
| --- | --- |
| See a space with its picture, a section, a page, its revisions and attachments | view |
| Export a space, section or page, without what the person can't view in it | view |
| Comment on a page, and delete an own comment | view |
| Delete the comment of someone else | manage |
| See the name and picture of a person | being signed in |
| Create, edit and reorder pages and sections inside; upload | edit |
| Delete, move (on item and destination, D3), change grants, make private | manage |
| Create spaces | Admin, or a role that can |
| Manage users and roles | Admin, or a role that can (D16) |
| Choose what a role can open and do, on its page | Admin |
| See and download the audit log, and choose how long it is kept | Admin |
| See, download and delete what people searched for | Admin |
| Save a page as a template, which everyone who can edit somewhere can use | Admin |
| Change the upload limits and the words that mean the same | Admin |

Admin skips every check (D1).

A role can also have a level in **all spaces**. That is like a grant on each space, also on ones made later, so it stops at private items too. With another level on the space itself, the higher one counts.

## Who can manage users

Someone who manages users, but isn't Admin, must not be able to become Admin (D16). So only Admin can:

- change what a role can open and do. The others don't see that part, because it names every space.
- change, delete or give Admin, or a role that manages users.
- edit, disable or reset the password of someone in one of those roles.

They can still put anyone, also themselves, in every other role, and so get its access. Give this only to people you trust with that. The rules are in `Admins.cs` and checked in each handler, inside the transaction that saves.

## How a check works

A user can act on a node if any of their roles has a grant of the required level on that node or on any ancestor up to its space. Going up stops at the first private item: grants on it still count, grants above it don't. With several grants, the highest level counts.

These are Postgres functions, used through `WikiDbContext` inside LINQ queries:

| In C# | Gives |
| --- | --- |
| `AccessToSpace(userId, spaceId)` | The level on a space |
| `AccessToNode(userId, nodeId)` | The level on one section or page, for one item or a short list |
| `AccessInSpaces(userId, spaceId)` | Every section and page the user can view, with the level. Without a space, everywhere |

What is deleted or doesn't exist gives no access, also for Admin. Only the recycle bin shows it, and only to an Admin.

Content a user can't view returns 404, not 403, so its existence and title stay hidden. The one exception is the ancestors of something the user can view (D13, below).

## What this implies

To let someone see Section A but not Section B, add them on Section A only, not on the space. To hide one section from people who can view the space, make it private and add the roles that may open it. On the access page that is **Everyone else: No access**, and the app shows such an item as **Limited**.

```
Network            IT: view
├── Wi-Fi          IT can view
└── Passwords      private, IT Managers: edit. IT can't view it
```

- A private section can contain another private one. Each starts again with only its own grants.
- Someone with manage on the space can't open a private section either, unless their role has a grant on it. So whoever makes something private must keep access themselves, and deleting a space or section says how many items in it they can't see. So does moving.
- There are no "deny" rules for a single role.

## Showing the way to a granted section

If a user can view Section A but not its space, the names of A's ancestors are shown as plain labels, not links, in the home page list, sidebar and breadcrumbs (D13). Only the names are shown: opening an ancestor returns 404, and its description and other children stay hidden. So don't put anything private in the name of a space or section that has grants below it.

## Every place that must check access

Showing content (needs view):

- Space, section and page views
- Previous and Next under a page
- The home page lists (also pinned, drafts, favorites, recently viewed and recently updated), sidebar tree, breadcrumbs and any other listing
- Keyword search results and their snippets
- Image and attachment downloads (served through the app, never as static files)
- Revision history and old revisions
- Comments
- Tags: suggestions, the list of pages with a tag, and how many there are
- Exports, also their index and file names

Changing content (needs the level in "Who can do what"), checked on the server when the request is handled, not only by hiding the button:

- Create, edit and reorder pages and sections; restore a revision; edit a space
- Save a draft, and show it again
- Upload and delete files (edit); who can view a page can download its files
- Delete a space, section or page
- Move, checked on the item and on the destination (D3)
- Copy, with view on the item and edit on the destination
- Add, change and remove grants; make private

A change to something the user can't view returns 404. If they can view it but lack the level, it returns 403.

Every handler that changes something calls `RequireAccessHandler` first, and so does the page that shows its form. It throws `NoAccessException`, which `NoAccessFilter` turns into the 404 or 403. Buttons someone can't use are hidden.

- Changing the order needs edit on the space or section around the item, not on the item. It goes past items the person can't view.
- Moving to a place the person can't view says the place is gone, like for one that doesn't exist.
- Someone can always throw away their own draft.
- A favorite needs view on the section or page.
- Only an Admin pins to Home, and pinning gives nobody access.

## Testing

A fixed test tree (two spaces, sibling sections, a subsection, a private section with a private page in it, pages) and a table of user, node and expected result, run against real Postgres. Every listed entry point gets a test that a user without access sees nothing, including the page title, except ancestor names under D13. Every listed change gets a test that a user one level short is refused and nothing is saved.
