# Database schema

The tables that exist today. Update this file in the same step as a migration. Planned tables are in [architecture.md, Data model](architecture.md#data-model).

```mermaid
erDiagram
    spaces ||--o{ nodes : "contains"
    nodes ||--|{ page_revisions : "has versions"

    spaces {
        bigint id PK
        varchar name "up to 200 characters"
        varchar slug UK "unique, also among deleted spaces"
        text description "optional"
        timestamptz deleted_at "empty = not deleted"
    }

    nodes {
        bigint id PK
        bigint space_id FK
        varchar title "copy of the newest title"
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
    }
```

## How to read it

- A **space** contains any number of pages. A **page** is one row in `nodes`, plus one row in `page_revisions` for every save.
- The page's text is only in `page_revisions`. The highest `number` is the current version.
- Nothing is really deleted: `deleted_at` is filled in, and the app hides the row. Deleting a space also marks its pages.
- The table is called `nodes`, not `pages`, because sections will be stored in it too (Milestone 3).

## Rules and indexes

| In the database | Why |
| --- | --- |
| `spaces.slug` is unique | Two spaces never get the same readable address |
| `page_revisions.node_id` + `number` is unique | When two people save at the same moment, only one succeeds |
| `nodes.space_id` + `title` has an index | Listing the pages of a space stays fast |

## Two people changing the same thing

Pages need no `rowversion` column: the unique revision number already stops the second save, and both texts are kept. Spaces have no such check, so the last save wins. When moving sections (Milestone 3) and permissions (Milestone 5) need one, Postgres has a hidden `xmin` column that EF Core can use as a row version.

EF Core also keeps its own table, `__EFMigrationsHistory`, listing the migrations already applied.
