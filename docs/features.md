# What WikiNatin does, and why

The rules behind the screens, for whoever changes one. What a rule is for is often not visible in the code. The names are those of the folders in `src/WikiNatin.Web/Features/`. Who may do what is in [design/permissions.md](design/permissions.md).

## Spaces and Sections

- Two spaces can have the same name. Their addresses differ, because the id finds the space.
- Deleting asks first, and says how many pages and sections go with it. Items the person can't view are counted, but not named.
- **Arrange** shows the tools to change the order, so nobody moves something by accident. Every move is saved right away. Everything that can be dragged can also be moved with the arrow keys and from a menu.
- **Move** needs manage on the item and on the place it goes to. When someone would gain or lose access, it shows who, and asks. If access changes in the meantime, it asks again.
- **Copy** takes only the newest version. Limited items inside are left out, because the copy gets the access of its new place and would open them to others. The page says so in general, without telling whether there are any.
- **Shared with you** on the home page lists what someone can view inside a place they can't. It is their only way in (D13).

## Pages

- Every save is a new version, and none is ever changed. Restoring an old one saves it again as the newest. The title is a part of it.
- When someone else saved the page in the meantime, the save stops and the text is kept. After that warning, saving again puts theirs on top.
- A **draft** is saved every few seconds, only for the person who writes. There is one for each page, and one for a new page in each place.
- The editor names its styles like Word: Normal and Heading 1 to 3. There is no alignment, so pages stay alike. Text pasted from elsewhere loses its own colors and fonts.
- A page stores the name of a color, not the color, so it is readable in light and dark.
- **Previous and Next** under the text follow the order of the sidebar, but only in the same section, because the next section is about something else. Pages someone can't view are skipped.
- A page with two or more headings lists them. The address of a heading changes with its words.

## Files

- An image is uploaded at once. Until the page is saved, only its uploader can open it. After 7 days without a page or draft it is deleted.
- An image that is pasted from another page is added to this one, but only if the person who saves can view it. Otherwise someone could write the address of a hidden image, and wait until a person with access saves the page.
- A file stays as long as any version of a page has it (D8). A copied page has the same file (D17).
- An Admin chooses the biggest file, the number on a page and the types. HTML, SVG and old Office files are left out at the start, because they can hold scripts or macros.
- Pictures of spaces and people are made smaller: 1200 and 400 pixels.
- The virus scan is off until who installs it turns it on, because it needs more memory than all the rest together. When the scanner doesn't answer, the file is refused.

## Search

- When no page has all the words, the pages with most of them are shown, and the page says so.
- Inside a space it searches that space, with an X to search everywhere.
- The **Search log** shows an Admin what people look for and don't find. Never who searched, and only the day. Records are deleted after a year.
- How it finds misspelled words is in [design/search.md](design/search.md).

## Tags

- Up to 10 on a page, 25 characters each. "VPN" and "vpn" are one tag, with the name it got first. A tag that no page has disappears.
- They are not in the history, so an old version comes back with the tags of today.
- When someone can't view any page with a tag, it takes on the spelling they type. Otherwise "layoffs" turning into "Layoffs" would tell that there is such a page.

## Comments

- Plain text, up to 2,000 characters. Not in search, and a copy of a page starts without them.
- Replies have one level, because deeper ones are too narrow on a phone. A comment takes up to 100.
- A deleted comment with replies shows "Comment deleted" until its last reply is gone.

## Shortcuts and the home page

- An Admin pins up to 10 items for everyone who can view them. Pinning gives nobody access.
- Only the last 50 pages someone opened are kept, so it never becomes a record of what they read.
- What a person can't view anymore is left out of every list, and comes back when they can.

## Templates

- Everyone who can write a page sees every template, also when they can't open the page it was made from. That is why only an Admin makes them, and why images, attachments and tags are left out.
- Saving under the same name replaces a template. There can be 50.

## Export

- Only the newest version of what the person can view. An item inside something hidden is left out.
- A zip takes at most 5,000 items and 1 GB of files, because the person waits while it is made.
- The browser makes the PDF, so the server needs no program that runs what people write. It takes at most 500 items and 100 MB of images, because the browser keeps all of it in memory. Letters that our font doesn't have, such as Japanese, are missing in a PDF, but not in HTML.

## Accounts

- Until the first account exists, every page leads to setup. Whoever opens the app first becomes Admin, so do that right after installing.
- A password has 12 to 128 characters, and no rules about symbols. Very common ones are refused.
- After 5 wrong tries an account is locked for 15 minutes. One address can try 20 wrong passwords in 5 minutes.
- The link for a forgotten password works once, for an hour. Opening it changes nothing, because mail programs open links too. Every email gets the same answer, so nobody can find out who has an account.
- With the company login ([company-login.md](company-login.md), D23), the email decides who someone is only the first time. After that it is the id of the company account, because an email can go to a new colleague. A user who has one is never connected to a second one by itself.
- An email only counts when the service vouches for it. Private Google accounts and Microsoft guests don't count, because there someone else decides which email they have.
- Signing in with a company account deletes the password, or it would still work after someone leaves. Admin keeps theirs, but not a temporary one. Someone without a password gets no link for a forgotten one while the company login is on.
- That sign-in lasts 12 hours, also for someone who is busy all day, because the company doesn't tell the wiki when someone leaves.
- With Windows accounts ([windows-login.md](windows-login.md), D24), the same rules hold, but an Admin fills in the account of each user instead of matching an email. What IIS says about someone only counts on `/signin/windows`. Everywhere else only our own cookie signs in, or everyone with an account at the company would come in.
- After signing in with Windows once, the sign-in page goes there by itself. Signing out stops that, and so does an account that is refused, or nobody could reach the form with the password.
- Light or dark is in a cookie and not in the account, because it is about a screen.

## Users and Roles

- There is no public sign-up. A new user gets a temporary password, and has to choose their own first, unless they sign in with a company account or Windows.
- "Disconnect company account" is for someone who got a new one. It signs them out, and the email decides again.
- The user and their roles are read again on every request, so a change counts right away.
- A user is never deleted, only disabled, because pages say who wrote them. The last Admin can't be disabled.
- Whoever makes a space gets manage on it, through the role that lets them create spaces. With several, it is the one with the fewest people.

## Permissions

- What someone can't view answers 404, never 403, so nobody learns that it exists.
- A change that would take away your own manage is refused. Whoever makes an item private keeps access through one of their roles.
- **Who has access** shows where each level comes from. It uses its own query, so a test compares it with the access check, for every role on every item.

## About

- When a new version is out, an Admin sees a badge on About, in Settings. There it says which version, with links to what changed and how to upgrade (D25). The badge stays until the upgrade. Others don't see it, because they can't do anything about it.
- Only numbers are taken from GitHub's answer, so nothing else from there can end up on a page. Without internet, nothing happens and nobody sees an error.

## Audit

- An entry is saved together with the change, so neither happens without the other. Names are kept as they were.
- Nobody can change or delete an entry in the app. They are kept for 2 years, or 1 to 10 as an Admin chooses. Never less than a year, and changing it is recorded, so nobody can empty the log to hide something.
- Never passwords, emails, comments or searched words. Saved pages are left out, because the history has them.

## RecycleBin

- Only for an Admin, because it names private things too.
- Everything that is deleted together gets the same time. So the bin shows one line for it, and restoring brings all of it back. What was deleted earlier stays in the bin.
- When the place around an item was deleted too, that has to be restored first. Putting the item somewhere else could open it to others.
- After 90 days, or 7 to 365 as an Admin chooses, it is deleted for good.
