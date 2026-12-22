# Keyword search

Postgres full-text search, with misspelling and short-form handling for Taglish. It ships before AI search, stays as the fallback when no model is configured, and is the keyword half of AI search's hybrid retrieval.

- Full-text search with the `simple` configuration, not `english`. English stemming mangles Tagalog words, and `simple` treats both languages the same (medium-high confidence).
- Results are filtered by permission in the same SQL query, before counting and paging. Snippets come from `ts_headline`, whose output is not safe HTML: plain text can contain a literal `<script>`. Have it mark matches with placeholder markers, HTML-encode the whole snippet, then turn the markers into `<mark>` tags.
- Titles rank above body matches.

## Misspellings and short forms

People misspell and shorten words in both pages and searches ("pano" for "paano"), so matching has to work both ways (D7).

1. **Titles:** `pg_trgm` trigram matching.
2. **Body text:** a `search_words` table holds every distinct word in current page text, with a trigram index. Each search word is expanded to its similar words from that table ("pano" → "paano", "panu"), and all of them go into the full-text search. This covers body text without a trigram index over whole pages.
3. **Short forms** trigrams can't link ("d" for "hindi", "ung" for "yung") come from the Admin-editable `spelling_variants` list.

Similarity thresholds are tuned with the misspellings in the question log (F-89). Confidence: high for the approach, medium for the thresholds until tested.
