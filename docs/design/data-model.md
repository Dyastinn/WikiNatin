# Data model

Spaces get their own table, and sections and pages share one `nodes` table that forms the tree.

| Table | Key columns | Purpose |
| --- | --- | --- |
| spaces | id, name, slug, description, deleted\_at | Top-level containers |
| nodes | id, space\_id, parent\_id (null = top level), kind (section or page), title, slug, position, current\_revision\_id, deleted\_at | The tree of sections and pages |
| page\_revisions | id, node\_id, number, html, plain\_text, author\_id (nullable until M4, D5), created\_at | Every saved version of a page |
| uploads | id, node\_id, file\_path, mime\_type, size\_bytes, deleted\_at | Images and attachments, on a Docker volume |
| roles, user\_roles | role name; user and role pairs | Groups of users, on top of Identity's tables |
| grants | id, space\_id or node\_id, role\_id, level (view, edit, manage) | Who can access what (see [permissions.md](permissions.md)) |
| search\_words | word | Every distinct word in current page text, for misspelling expansion (see [search.md](search.md)) |
| spelling\_variants | group\_id, word | Short forms trigrams can't link (F-66) |
| page\_chunks | id, node\_id, revision\_id, chunk\_index, content, embedding, model\_name | AI search index (M9) |
| jobs | id, kind, node\_id, status, attempts, run\_after | Background work queue |

## Tree storage

An adjacency list, meaning each node stores its `parent_id`. Moving a section is a one-row update, and reading a subtree uses a recursive CTE in raw SQL. This handles thousands of pages easily (high confidence). The alternatives are closure tables and Postgres `ltree`. They make reads faster but moves harder, which isn't worth it at wiki scale.

## Soft delete

`deleted_at` instead of real deletes, so a recycle bin is possible later. Every query must filter it out, so set an EF global query filter on day one.

## Page text twice

Each revision stores the sanitized HTML for display and the plain text for search and AI chunking. The plain text is extracted once on save, not on every search.

## Page URLs

`/pages/{id}/{slug}` (D6). The id finds the page; the slug is only for reading, so renaming never breaks a link.
