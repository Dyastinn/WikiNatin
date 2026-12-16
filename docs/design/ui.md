# UI and front end

## Front end without a build

No Node, npm, Tailwind, daisyUI or Bootstrap.

- Third-party scripts (Tiptap, htmx) are downloaded once as ready-to-use files and committed under `wwwroot/lib/`, with their version written down.
- CSS is split into three files:
  - `tokens.css`: colors, spacing, fonts, radii and shadows as CSS variables.
  - `base.css`: element defaults.
  - `components.css`: buttons, fields, cards, the sidebar.
- Each component is a Razor partial or Tag Helper and appears on `/styleguide` (Development only, D11).
- Modals and dropdowns use the browser's `<dialog>` and `<details>`, plus htmx; no UI JavaScript library.

## Look

A clean, quiet settings-app style (like Untitled UI):

- White and near-white panels, gray text, one blue accent for links and the active item.
- 1px light borders, about 8px rounded corners, very soft shadows on fields and buttons.
- Dotted dividers between groups.
- A left nav with a blue bar on the active item, next to a content panel; two-column form grids.
- Compact text: 14px body, 13px labels.

Bootstrap was considered and rejected: reaching this look means overriding most of its defaults, and its JavaScript isn't needed.

## Font and icons

- **Inter**, self-hosted as `.woff2` files in `wwwroot/`. No Google Fonts call, so installs work offline.
- **Lucide** icons (ISC license), committed as SVG files only as needed.
