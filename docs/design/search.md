# Keyword search

Postgres full-text search, with misspelling and short-form handling for Taglish.

- Full-text search with the `simple` configuration, not `english`. English stemming mangles Tagalog words, and `simple` treats both languages the same (medium-high confidence).
- Results are filtered by permission in the same SQL query, before counting and paging. Snippets come from `ts_headline`, only for the 20 results shown and the first 100,000 characters of a page, because it is slow. Its output is not safe HTML, and it leaves out tags such as a `<script>` shown as an example. So `Headline.cs` hides those characters from it, has it mark matches with characters no text uses, and turns the result into a list of parts. `wiki-highlight` encodes each part and puts `<mark>` around the matches.
- Titles rank above body matches: a word in the title counts more than any number of times in the text.
- A word in a tag counts less than one in the title, and more than any number in the text. When a tag was found, the result shows the tags of the page.
- `page_search` has the words of the newest version of each page, and of its tags. A trigger (`fill_page_search`) fills it in when a version is saved, so every way to save a page counts, also a copy. Two more on `page_tags` do the same when tags change.
- Slashes and `<` `>` become spaces, in pages and in searches. Postgres would read "user/password" as one word, and skip what is after a `<script>` shown as an example.
- A page has all the words of a search, in any order. `"Words in quotes"` must follow each other, `-word` leaves pages out, and `or` finds either (`websearch_to_tsquery`). A word also finds the words that begin with it, from 3 letters: "rout" finds "router".
- When no page has all the words, the results are the pages that come closest, and the page says so. People describe a problem in a whole sentence, and one word that no page has would hide the right page. A word that few pages have counts more than one such as "the", twice as much in a title, and one and a half times in a tag. At most 20 pages, and only those with at least half the score of the best one. An Admin still sees such a search as "Found nothing", because a page may be missing.
- Postgres takes about 1 MB of different words for one page. With more, only the title and the first 100,000 characters can be found, so saving never fails on it.

## Misspellings and short forms

People misspell and shorten words in both pages and searches ("pano" for "paano"), so matching has to work both ways (D7).

1. **Similar words:** a `search_words` table holds every distinct word in titles and page text, with a trigram index. Each search word is expanded to its similar words from that table ("pano" → "paano", "panu"), and all of them go into the full-text search. This covers all text without a trigram index over whole pages. The trigger that fills `page_search` adds the words. Words that no page has anymore stay, because they find nothing.
   - Similar means a trigram similarity of 0.3 or more, and at most 1 letter different, or 2 in words of 7 letters or more. Hyphens don't count, so "wifi" finds "Wi-Fi".
   - The same goes for the beginning of a longer word, so "prnt" also finds "printer" and "printing". Only when no page has a word that begins as typed, or "reset" would find "restart", and when the first two letters and the last are right.
   - At most 8 similar words for each of the first 10 words. Words with numbers, words in quotes and words left out with `-` are only searched as typed.
   - Matches of the word as typed count 4 times as much, so they come first, unless another page has a similar word in its title.
   - Not found: two swapped letters in a word shorter than 7 letters ("raer" for "rare").
2. **Short forms** trigrams can't link ("d" for "hindi", "ung" for "yung") come from the Admin-editable `spelling_variants` list, in Settings, Search. A search for any word in a group searches all of them. The list starts with about 350 groups: Taglish short forms, IT and office abbreviations, and Tagalog words with their English ones, such as "sira" and "broken" (in the migrations `AddSpellingVariants`, `AddMoreSpellingVariants` and `AddActionWords`). To add more for every install, make a new migration like the second one, which skips groups an Admin already has words of. Keep each word in one group, and leave out short forms with two meanings, such as "jan" for "diyan".

Similarity thresholds are tuned with the misspellings in the tests, and later with the Search log (F-105). Confidence: high for the approach, medium for the thresholds until tested.
