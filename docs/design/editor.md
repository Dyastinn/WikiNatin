# Editor and uploads

Pages are written in Tiptap and saved as sanitized HTML with a plain-text copy.

## Saving a page

1. The browser posts Tiptap's HTML, plus the revision number the editor started from.
2. If the page has a newer revision, the save is refused and the user keeps their text (edit conflict, F-18).
3. The server sanitizes the HTML with an allowlist (the HtmlSanitizer library). Never trust the editor's output, since anyone can post raw HTML.
4. The server extracts plain text, then writes a new `page_revisions` row and points the node at it.
5. The search word list is refreshed for the page's words.
6. If AI search is on, it adds an indexing job for the page.

## Uploads

Images and attachments go to a Docker volume and are served through a page handler that checks permissions first. Files are kept while any revision uses them (D8). SVG and HTML are downloaded as files, never shown inline.
