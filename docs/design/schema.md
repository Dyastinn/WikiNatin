# Database schema

The tables that exist today. Update this file in the same step as a migration. Why some of them are the way they are is in [architecture.md](architecture.md#data-model).

```mermaid
erDiagram
    spaces ||--o{ nodes : "contains"
    nodes |o--o{ nodes : "section contains"
    nodes ||--o{ page_revisions : "has versions"
    nodes ||--o| page_search : "is found by"
    nodes |o--o{ search_records : "was opened from"
    spaces |o--o{ grants : "opened by"
    nodes |o--o{ grants : "opened by"
    roles ||--o{ grants : "gets"
    users |o--o{ page_revisions : "saved"
    nodes ||--o{ page_files : "has"
    files ||--o{ page_files : "is on"
    users ||--o{ page_drafts : "is writing"
    users ||--o{ favorites : "marked"
    users |o--o{ audit_entries : "did"
    nodes ||--o{ comments : "has"
    nodes ||--o{ page_tags : "has"
    tags ||--o{ page_tags : "is on"
    users ||--o{ comments : "wrote"
    nodes ||--o{ favorites : "is one of"
    nodes ||--o| pinned_items : "is on Home"
    users ||--o{ page_views : "opened"
    nodes ||--o{ page_views : "was opened"
    nodes |o--o{ page_drafts : "page or section"
    spaces |o--o{ page_drafts : "new page in"
    files |o--o{ spaces : "is the picture of"
    files |o--o{ users : "is the picture of"
    users |o--o{ nodes : "created"
    users |o--o{ spaces : "created"

    spaces {
        bigint id PK
        varchar name "up to 200 characters"
        varchar slug UK "unique, also among deleted spaces"
        text description "optional"
        bigint picture_id FK "its picture, empty = a color"
        timestamptz created_at "empty for older spaces"
        bigint created_by_id FK "the user, empty for older content"
        timestamptz deleted_at "empty = not deleted"
    }

    nodes {
        bigint id PK
        bigint space_id FK
        bigint parent_id FK "the section it is in, empty = top level"
        integer kind "0 = page, 1 = section"
        varchar title "section name, or newest page title"
        integer position "order in its space or section"
        boolean is_private "access from above stops here"
        timestamptz created_at "empty for older sections"
        bigint created_by_id FK "the user, empty for older content"
        timestamptz deleted_at "empty = not deleted"
    }

    page_revisions {
        bigint id PK
        bigint node_id FK
        integer number "1, 2, 3..."
        varchar title "up to 200 characters"
        text html "cleaned before saving"
        text plain_text "for search"
        timestamptz created_at
        bigint author_id FK "the user, empty for older versions"
    }

    page_search {
        bigint node_id PK "the page"
        tsvector search_vector "words of the newest version and the tags"
    }

    audit_entries {
        bigint id PK
        timestamptz at
        bigint actor_id FK "empty = on the server"
        varchar actor_name "as it was then"
        varchar action
        varchar subject "names, as they were then"
        varchar details
    }

    audit_settings {
        int id PK "always 1"
        int keep_years
    }

    recycle_bin_settings {
        int id PK "always 1"
        int keep_days
    }

    search_records {
        uuid id PK "random"
        varchar words "lowercase, up to 200 characters"
        int found_count
        date searched_on
        bigint opened_page_id FK "empty = none opened"
    }

    search_words {
        text word PK "in the newest version of a page, or was"
        text letters "without hyphens, filled in by the database"
    }

    spelling_variants {
        bigint id PK
        text_array words "one group, such as hindi, di, d"
    }

    grants {
        bigint id PK
        bigint role_id FK
        bigint space_id FK "either this"
        bigint node_id FK "or this, a section or page"
        integer level "1 = view, 2 = edit, 3 = manage"
    }

    files {
        bigint id PK
        varchar name "what people see"
        varchar storage_key UK "random name on disk"
        varchar content_type "chosen by the app"
        bigint size "in bytes"
        timestamptz created_at
        bigint created_by_id FK
    }

    page_files {
        bigint node_id PK "the page"
        bigint file_id PK
        boolean is_in_text "an image in the text, not an attachment"
        timestamptz added_at
        bigint added_by_id FK
        timestamptz deleted_at "empty = not deleted"
    }

    file_limits {
        integer id PK "always 1"
        integer max_megabytes
        integer max_files "on one page"
        varchar types "allowed endings, with spaces between"
    }

    comments {
        bigint id PK
        bigint node_id FK "the page"
        bigint author_id FK
        bigint reply_to_id FK "the comment it answers, empty = none"
        varchar text "plain, up to 2,000 characters"
        timestamptz created_at
        timestamptz deleted_at "empty = not deleted"
    }

    page_templates {
        bigint id PK
        varchar name UK "up to 100 characters"
        text html "cleaned, without images"
        timestamptz updated_at
    }

    tags {
        bigint id PK
        varchar name "up to 25 characters"
        text key UK "in lowercase, filled in by the database"
    }

    page_tags {
        bigint node_id PK "the page"
        bigint tag_id PK
    }

    favorites {
        bigint user_id PK
        bigint node_id PK "a section or page"
        timestamptz added_at
    }

    pinned_items {
        bigint node_id PK "a section or page"
        timestamptz pinned_at "also the order"
    }

    page_views {
        bigint user_id PK
        bigint node_id PK "the page"
        timestamptz viewed_at "the last time"
    }

    page_drafts {
        bigint id PK
        bigint user_id FK "who is writing"
        bigint page_id FK "empty for a new page"
        bigint space_id FK "only for a new page"
        bigint section_id FK "only for a new page in a section"
        integer revision_number "started from this version, 0 = new page"
        varchar title "can be empty"
        text html "cleaned before saving"
        bigint[] file_ids "attachments not saved with the page yet"
        text[] tag_names "all tags the page will have"
        timestamptz updated_at
    }
```

## How to read it

- A **space** contains sections and pages. A **section** is one row in `nodes`, and can contain pages and more sections, to any depth.
- A **page** is one row in `nodes`, plus one row in `page_revisions` for every save.
- The page's text is only in `page_revisions`. The highest `number` is the current version.
- **page_search** has the words of that version and of the tags, ready to search. The database fills it in by itself when a version is saved or the tags change ([search.md](search.md)).
- **search_words** lists every word of letters in pages, to find the ones that look like a misspelled word. The database adds to it when a version is saved.
- **audit_entries** has who changed access, people and settings, and who deleted or exported something. **audit_settings** is one row, with how long that is kept.
- **recycle_bin_settings** is one row, with after how many days deleted things are deleted for good.
- **search_records** has what people searched for in the last year, never who.
- **spelling_variants** has the groups of words that mean the same, which an Admin edits in Settings, Search.
- A **draft** is text someone hasn't saved yet. Only they see it, and it is really deleted when they save the page.
- **comments** are plain text under a page. A reply points to the comment it answers, never to another reply.
- **tags** has each tag once, and `page_tags` says which pages have it. A tag that no page has is really deleted.
- **page_templates** has the texts a new page can start from. An Admin makes them from pages.
- **favorites** and **page_views** are the lists on someone's home page. Only they see them. Only the newest 50 views of each person are kept.
- **pinned_items** has what an Admin put on Home for everyone who can view it.
- A **file** is stored once, on disk, and `page_files` says which pages have it. Copying a page adds a row there, not a second file. A file without a page is the picture of a space or person, or an image in a text that isn't saved yet.
- **file_limits** has one row: what an Admin set in Settings, Files.
- A **grant** gives a role access to a space, section or page and what is in it ([permissions.md](permissions.md)). The functions `access_to_space`, `access_to_node` and `access_in_spaces` answer who can do what.
- Apart from drafts, tags, templates, search records, old audit entries, favorites, pins, views, accounts and grants, nothing is really deleted right away: `deleted_at` is filled in, and the app hides the row until it expires in the recycle bin. Deleting a space or section also marks everything in it.
- Sections and pages share the `nodes` table because they form one tree. `parent_id` points to the section above. The function `node_and_inside` gives an item and everything in it, at every level, also what is deleted.

## Rules and indexes

| In the database | Why |
| --- | --- |
| `spaces.slug` is unique | Two spaces never get the same readable address |
| `page_revisions.node_id` + `number` is unique | When two people save at the same moment, only one succeeds |
| `page_drafts.user_id` + `page_id` + `space_id` + `section_id` is unique, and empty counts as equal | One draft for each person and place |
| `grants.role_id` + `space_id` + `node_id` is unique, and exactly one place is filled in | A role has one level in a place |
| `comments.node_id` + `id` has an index | Listing the newest comments of a page stays fast |
| `nodes.space_id` + `parent_id` + `position` has an index | Listing what is in a space or section stays fast |

The app, not the database, checks that a parent is a section in the same space (`CheckPlaceHandler`).

## Two people changing the same thing

Pages need no `rowversion` column: the unique revision number already stops the second save, and both texts are kept. Spaces have no such check, so the last save wins.

Adding, copying, reordering, moving and deleting lock the row of the space for a moment (`LockTreeAsync`), so these happen one at a time. So a page saved while its section is being deleted is either deleted with it or refused, never left behind. The lock also stops two sections from being moved into each other. A move to another space locks both, always the lowest id first, so two opposite moves never wait for each other.

## Users and roles

ASP.NET Core Identity brings these tables. The last ones are empty.

| Table | What it holds |
| --- | --- |
| `users` | Name, picture, email (also the sign-in name), hashed password, whether it must be changed, lockout, and since when the user is disabled. The email is unique, ignoring capitals |
| `roles` | Name and description, the level in all spaces, and whether the role can create spaces and manage users. **Admin** is made at setup |
| `user_roles` | Which user has which role |
| `data_protection_keys` | The keys that protect the sign-in cookie and the forms, so an update of the app signs nobody out. A backup of the database contains them |
| `user_logins` | The account at work of a user: the address of the company login (D23) or "Windows" (D24), and the id of the account there |
| `user_claims`, `user_tokens`, `role_claims` | Nothing |

EF Core also keeps its own table, `__EFMigrationsHistory`, listing the migrations already applied.
