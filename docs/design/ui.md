# UI and front end

## Front end without a build

No Node, npm, Tailwind, daisyUI or Bootstrap.

- Third-party scripts (Tiptap, htmx) are downloaded once as ready-to-use files and committed under `wwwroot/lib/`, with their version written down.
- Tiptap is many small packages, so a script packs the official ones into one file with esbuild, a standalone program. It needs no Node or npm, checks every download against its official checksum, and is run only to update Tiptap. The result is committed, so building WikiNatin never runs it. Tested Dec 22, 2026 with Tiptap 3.35.3: it works under our Content Security Policy with `injectCSS: false`.
- pdfmake makes the PDF export in the browser (`js/export-pdf.js`). To update it, replace the file and its version under `wwwroot/lib/pdfmake/`, and look at a PDF with every kind of block.
- Our CSS has a file for each subject. `_Layout.cshtml` loads them in this order, because with equal rules the last one counts:
  - `tokens.css`: colors, spacing, fonts, radii and shadows as CSS variables. Each color has a light and a dark value, so nothing else needs to know which one is on. Never write a color anywhere else, and add new pairs of text and background to `ThemeTests`.
  - `base.css`: element defaults.
  - `layout.css`: the frame of every screen, with the menu, the sidebar and its tree.
  - `icons.css`: which file each icon is.
  - `components.css`: what is on the pages, such as lists, tables, cards, tags and buttons.
  - `forms.css`: fields, checkboxes and choices.
  - `prose.css`: the text of a wiki page, while reading and writing.
  - `editor.css`: writing a page, and the tools of the editor.
- Each component is a Razor partial or Tag Helper and appears on `/styleguide` (Development only, D11).
- Modals and dropdowns use the browser's `<dialog>` and `<details>`, plus htmx; no UI JavaScript library.

## Forms

Every text box in a form that saves something uses `<wiki-field>`; search boxes have their own partials. Required fields get a red * by themselves, from `[Required]` in the form class.

After something is saved, created or deleted, a short message says so on the next page (`this.ShowMessage("Pages.Saved")`). It only shows at the address that the save leads to, so another tab doesn't take it. It goes away after 5 seconds or with its X, so never use it for errors or anything people must read.

## Notes

No note for what people already know or can see, such as what a copy or a PDF is. A note stays only when leaving it out would surprise someone, harm something, or leave them stuck: access that changes, something left out, something that can’t be undone. One short sentence, without a list.

## Lists

- A table to look things up in, such as Users, has `_ListSearch` above it and `_TablePager` below it. The query uses `LikePatterns.From` with `ILIKE`, and `ToCountedListAsync`, which also counts. On a phone each row becomes a block.
- Search results also use `CountedList`, to say how many pages were found, but with `_Pager`.
- Other lists that can grow use `ToPagedListAsync` and `_Pager`, with only Previous and Next, because they don't need the count.

## Screen sizes

- Phones first: plain blocks that stack, wrapping rows, and widths that shrink. Add a media query only when that isn't enough.
- The main menu is a bar at the top on every screen: Home, Spaces, Settings (for Admin and who manages users), the search box and the account; Ask later. Below 768px the search box has its own row. The left side shows the tree of the open space. In Settings it lists Users and Roles, and for Admin also Files, Templates, Search, Search log, Audit log and Recycle bin.
- The tree shows on the pages of a space, section and page, not on forms or while writing. On phones a button in the top bar slides it in. It shows up to 50 items per level, then a "More…" link, and always the page you are on. Sections you opened stay open on the next page: `sidebar.js` keeps up to 50 of them in a cookie, which the server reads.
- What you can do on a page is in the **Actions** panel, right of the content: a page fills it with `@section Actions` and `wiki-button="Action"`. It stays in view while scrolling. Below 1080px a button in the top bar opens it. Buttons that belong to a form, such as Save, stay with the form.
- The page column, forms and windows grow with the screen.
- After scrolling down one screen, or at the end of a shorter page, a round button at the bottom right goes back to the top.
- Nothing stops at a fixed width. Use the width and text tokens in `tokens.css`, or `vw`. Text also grows a little on screens wider than about 1400px, so long lines stay readable.
- Touch styles use `pointer: coarse`: 44px targets and 16px text in fields.
- While writing a page, the bar with Save and the row of tools stay on top. On phones the tools are one row that scrolls sideways, and menus open at the bottom of the screen.
- Anything you can drag can also be moved with the keyboard and from its menu (⋮). Dragging works only after pressing Arrange. Changing the order works with a mouse and with touch; dragging to the sidebar only with a mouse, because on phones the sidebar covers the page.
- Times use `<wiki-time>`: the server writes UTC, and the browser shows it in the time zone of the person reading.
- Wide content, such as tables and code in pages, scrolls inside its own box, never the whole page.

## Look

A clean, quiet settings-app style (like Untitled UI):

- White and near-white panels, gray text, one blue accent for links and the active item.
- 1px light borders, about 8px rounded corners, very soft shadows on fields and buttons.
- Dotted dividers between groups.
- **Titles.** A page that a menu or a link goes to has a large title (`page-title`), and in Settings a divider under it. A form that you open and leave again, such as New space, has a small one. No icons in titles.
- **Buttons.** First the main one (`Primary`, or `Danger` for deleting), then Cancel as a `Link`, also in the bar while writing. One main button in a form.
- **Buttons in a list.** Adding or bringing back is `Secondary` with an icon. Removing or deleting is a `Link` without one. What can't be undone asks first: on its own page, or with `data-confirm` and `confirm.js`.
- An icon means one thing: Plus is new or add, Pencil is edit or rename, Trash2 is delete, Download is export, X is close or take off.
- The box above a table says what it searches: "Search users".
- A top bar with a blue line under the active item, above a content panel; two-column form grids.
- Compact text on normal screens: 14px body, 13px labels, 16px for wiki pages. All of it grows on large screens. Writing and reading use the same column.

Bootstrap was considered and rejected: reaching this look means overriding most of its defaults, and its JavaScript isn't needed.

## Font and icons

- **Inter**, self-hosted as `.woff2` files in `wwwroot/`. No Google Fonts call, so installs work offline.
- **Lucide** icons (ISC license), committed as SVG files only as needed.
