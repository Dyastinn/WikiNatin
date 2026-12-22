# Keyword search

Postgres full-text search, with misspelling and short-form handling for Taglish. It ships before AI search, stays as the fallback when no model is configured, and is the keyword half of AI search's hybrid retrieval.

- Full-text search with the `simple` configuration, not `english`. English stemming mangles Tagalog words, and `simple` treats both languages the same (medium-high confidence).
- Results are filtered by permission in the same SQL query, before counting and paging. Snippets come from `ts_headline`, only for the 20 results shown and the first 100,000 characters of a page, because it is slow. Its output is not safe HTML, and it leaves out tags such as a `<script>` shown as an example. So `Headline.cs` hides those characters from it, has it mark matches with characters no text uses, and turns the result into a list of parts. `wiki-highlight` encodes each part and puts `<mark>` around the matches.
- Titles rank above body matches: a word in the title counts more than any number of times in the text.
- `page_search` has the words of the newest version of each page. A trigger (`fill_page_search`) fills it in when a version is saved, so every way to save a page counts, also a copy.
- Slashes and `<` `>` become spaces, in pages and in searches. Postgres would read "user/password" as one word, and skip what is after a `<script>` shown as an example.
- A page has all the words of a search, in any order. `"Words in quotes"` must follow each other, `-word` leaves pages out, and `or` finds either (`websearch_to_tsquery`). Only whole words are found, until misspellings (F-62).
- Postgres takes about 1 MB of different words for one page. With more, only the title and the first 100,000 characters can be found, so saving never fails on it.

## Misspellings and short forms

People misspell and shorten words in both pages and searches ("pano" for "paano"), so matching has to work both ways (D7).

1. **Titles:** `pg_trgm` trigram matching.
2. **Body text:** a `search_words` table holds every distinct word in current page text, with a trigram index. Each search word is expanded to its similar words from that table ("pano" → "paano", "panu"), and all of them go into the full-text search. This covers body text without a trigram index over whole pages.
3. **Short forms** trigrams can't link ("d" for "hindi", "ung" for "yung") come from the Admin-editable `spelling_variants` list.

Similarity thresholds are tuned with the misspellings in the question log (F-89). Confidence: high for the approach, medium for the thresholds until tested.
