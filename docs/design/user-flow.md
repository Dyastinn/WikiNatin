# User flow

How a person moves through WikiNatin today. Update this file when a step adds or removes a page.

## Finding and managing

```mermaid
flowchart TD
    Home["Home: favorites, pinned, your drafts, recently viewed and updated, shared with you"]
    Spaces["Spaces: all of them"]
    NewSpace["New space"]
    Space["Space: its sections and pages"]
    NewSection["New section"]
    Section["Section: its sections and pages"]
    RenameSection["Rename section"]
    DeleteSection{"Delete this section and everything in it?"}
    EditSpace["Edit space"]
    DeleteSpace{"Delete this space and everything in it?"}
    Page["Page: read"]
    NewPage["New page"]
    EditPage["Edit page"]
    History["Page history"]
    Old["Old version: read"]
    DeletePage{"Delete this page?"}

    Home -->|Spaces| Spaces
    Home -->|Open a page| Page
    Home -->|Open a draft| EditPage
    Spaces -->|New space| NewSpace
    NewSpace -->|Save| Space
    Spaces -->|Open a space| Space
    Space -->|Edit| EditSpace
    EditSpace -->|Save| Space
    Space -->|Delete| DeleteSpace
    DeleteSpace -->|Yes| Spaces
    DeleteSpace -->|Cancel| Space
    Space -->|New page| NewPage
    NewPage -->|Save| Page
    Space -->|Open a page| Page
    Space -->|New section| NewSection
    NewSection -->|Save| Section
    Space -->|Open a section| Section
    Section -->|New section| NewSection
    Section -->|Rename| RenameSection
    RenameSection -->|Save| Section
    Section -->|Delete| DeleteSection
    DeleteSection -->|Yes| Space
    DeleteSection -->|Cancel| Section
    Section -->|New page| NewPage
    Section -->|Open a page| Page
    Page -->|Edit| EditPage
    EditPage -->|Save| Page
    Page -->|History| History
    History -->|Open a version| Old
    Old -->|Restore| Page
    Old -->|See the current version| Page
    Page -->|Delete| DeletePage
    DeletePage -->|Yes| Space
    DeletePage -->|Cancel| Page
```

On a space or section page you can also press Arrange to drag items into another order, add a page or section below one of them, or move or copy one to another place, also in another space. When a move changes who can open something, a page shows who gains or loses access and asks first. Copy and Move are also in the actions of a section or page. After a copy, you go to the copy. After deleting a page or section, you go to the section it was in, or to the space.

## Writing and saving a page

```mermaid
flowchart TD
    Open["Open New page or Edit page"]
    Write["Write, saved as a draft every few seconds"]
    Action{"Save or leave?"}
    Unsaved{"Newest text not in the draft yet?"}
    Ask{"Browser asks: leave anyway?"}
    Left["Leaves the form"]
    Valid{"Title filled in and content accepted?"}
    Conflict{"Did someone else save this page meanwhile?"}
    Error["Shows what is wrong, text is kept"]
    Warning["Warns and links to their version, text is kept"]
    Saved["Saved as a new revision, opens the page"]

    Open --> Write
    Write --> Action
    Action -->|Leave| Unsaved
    Unsaved -->|No| Left
    Unsaved -->|Yes| Ask
    Ask -->|Leave| Left
    Ask -->|Stay| Write
    Action -->|Save| Valid
    Valid -->|No| Error
    Error --> Write
    Valid -->|Yes| Conflict
    Conflict -->|Yes| Warning
    Warning --> Write
    Conflict -->|No| Saved
```

Leaving keeps the draft. Opening the form again shows it, with a button to delete it. If someone else saved the page since then, the warning shows right away.

A new page can't have a conflict, because nobody else has it open yet. After the warning, saving again replaces the other person's version, which stays stored as an older revision.

## Addresses

| Page | Address |
| --- | --- |
| Sign in | `/signin`, with `?returnUrl=` for the page to go back to |
| Sign in with a company account. The company sends people back to the second one | `/signin/company`, `/signin-oidc` |
| Sign in with a Windows account, in IIS | `/signin/windows` |
| Sign out | `/signout` (only receives forms) |
| Forgot password: asks for the email. The link in it leads to a form for a new password | `/forgot-password`, `/reset-password?user=&code=` |
| Every page needs signing in, except these and setup | |
| Users, in Settings, for who manages users | `/users`, `/users/new`, `/users/edit/{id}`, `/users/disable/{id}`, `/users/reset-password/{id}`, `/users/disconnect/{id}` |
| Account settings: own name, picture, light or dark, and password | `/account`. With a temporary password, every other page leads here |
| Roles, in Settings, for who manages users | `/roles`, `/roles/new`, `/roles/{id}`, `/roles/edit/{id}`, `/roles/delete/{id}` |
| Files, in Settings, for Admin | `/settings/files` |
| Search, in Settings, for Admin: words that mean the same | `/settings/search` |
| Search log, in Settings, for Admin: what people searched for | `/settings/searches`, with `?show=nothing`, `notopened` or `opened`, `&q=` and `&p=` |
| Templates, in Settings, for Admin | `/settings/templates` |
| Save a page as a template, for Admin | `/templates/new/{page id}` |
| About, in Settings, for who manages users: the version. An Admin also sees when a new one is out | `/settings/about` |
| Recycle bin, in Settings, for Admin | `/settings/recycle-bin`, with `&q=` and `&p=` |
| Audit log, in Settings, for Admin | `/settings/audit`, with `?show=access`, `deleted`, `people`, `settings` or `exports`, `&q=` and `&p=` |
| Access, needs manage | `/access?space={id}`, or `/access?item={id}` for a section or page |
| Setup, only until the first account exists | `/setup` |
| Home, with what is pinned, someone's drafts and favorites, what they opened last, what anyone changed last, and what is shared with them inside places they can't view | `/`, with `?d=` for more drafts, `?f=` for more favorites and `?s=` for more shared items |
| Spaces someone can view | `/spaces`, with `?p=` for more |
| All pages with a tag that someone can view, by space | `/tags/{id}/{slug}`, with `?p=` for more |
| Tags that exist, while someone types one | `/tags/suggestions?q={text}` (only for `tags.js`) |
| Search in the pages someone can view, from the box in the top bar | `/search?q={words}`, with `&space={id}` for only one space and `&p=` for more |
| Page not found, not allowed, or something failed. Shown at the address someone asked for | `/error` (only used by the app itself) |
| New space, for Admin and roles that can create spaces | `/spaces/new` |
| Space | `/spaces/{id}/{slug}` |
| Edit space | `/spaces/edit/{id}` |
| Delete space | `/spaces/delete/{id}` |
| New section | `/sections/new/{space id}`, or with `?section={id}` inside a section and `&below={id}` under another item |
| Section | `/sections/{id}/{slug}` |
| Rename section | `/sections/rename/{id}` |
| Delete section | `/sections/delete/{id}` |
| Arrange | `?arrange=true` on a space or section |
| Move | `/sections/move/{id}`, with `?to={id}` for the section that is open, `?space={id}` for another space, `?spaces=true` for the list of spaces and `?arrange=true` to go back to the list |
| Copy | `/sections/copy/{id}`, with the same as Move |
| Add a picture to the text, or an attachment | `/files/add`, with `?item={id}` for a page, or `?space={id}&section={id}` for a new one (only receives uploads) |
| Download a file | `/files/{id}` |
| Change the order | `/sections/reorder/{id}` (only receives forms) |
| Sidebar, one section | `/sections/tree/{id}` (only a piece of a page, loaded by htmx) |
| New page | `/pages/new/{space id}`, or with `?section={id}` inside a section |
| Page | `/pages/{id}/{slug}`, with `?c=` for more comments |
| Add a comment | `/comments/new/{page id}` (receives the form under a page, and shows it again when the comment is refused) |
| Delete a comment | `/comments/delete/{id}` |
| Add a section or page to the favorites, or remove it | `/favorites/{id}` (only receives forms) |
| Pin a section or page to Home, or unpin it, for Admin | `/pins/{id}` (only receives forms) |
| Export | `/export?space={id}`, or `/export?item={id}` for a section or page, with `&format=html` or `markdown` to download it |
| Edit page | `/pages/edit/{id}` |
| Delete page | `/pages/delete/{id}` |
| Page history | `/pages/history/{id}` |
| Old version | `/pages/history/{id}/{number}` |

The slug can be left out or wrong: the id finds the page.
