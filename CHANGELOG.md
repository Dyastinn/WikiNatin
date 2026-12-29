# Changelog

What changed for people who use or run WikiNatin. Newest first.

## Unreleased

- Previous and Next under a page, to read a section from top to bottom.
- One command to upgrade without Docker: `sudo wikinatin upgrade` on Ubuntu, `.\wikinatin upgrade` on Windows. It makes a backup first.
- Admins see in Settings when a new version is out, with links to what changed and how to upgrade. For this, the wiki asks GitHub once a day. `CHECK_FOR_UPDATES=false` turns it off ([docs/settings.md](docs/settings.md#new-versions)).

## 0.1.0

The first version, on the way to 1.0:

- Spaces, sections in sections, and pages, with an editor, images, attachments, drafts and every old version.
- Dark mode: like your device, or as you choose in Account settings.
- An audit log for Admin: who changed access, people and settings, and who deleted or exported something.
- A record for Admin of what people search for and don't find, without names, kept for a year.
- "Forgot password?" on the sign-in page, which emails a link. It needs a mail server or a service such as SendGrid.
- Installs with the same few commands on Linux, Windows and a Mac, without settings to fill in first. Nothing is built: it downloads a ready-made image, for Intel and ARM.
- Installs without Docker too, as a normal service on Ubuntu Server and Windows Server, or in IIS.
- Sign in with a company account, such as Microsoft or Google ([docs/company-login.md](docs/company-login.md)).
- Or, in IIS, with a Windows account from the Active Directory ([docs/windows-login.md](docs/windows-login.md)).
- A backup every day if you turn it on with `DAILY_BACKUP=on` in `.env`, one command to make one now, and one to restore it.
- Optional virus scan of uploads with ClamAV.
- Export of a page, section or space, as PDF, HTML or Markdown.
- Comments on pages, with replies.
- A recycle bin for Admin, to bring back deleted spaces, sections and pages. After 90 days, or the time an Admin chooses, they are deleted for good.
- Tags on pages, to find the ones about the same thing in every space.
- Templates to start a new page from.
- A home page with what an Admin pinned, your drafts and favorites, and the pages you opened or anyone changed last, next to a page with all spaces.
- Accounts, roles, and access for each space, section and page.
- Search that also finds misspelled words, Taglish short forms and words that mean the same.
- Install, upgrade, backup and restore ([docs/install.md](docs/install.md)).
- Search engines and AI crawlers can't read anything in the wiki, and are asked to stay away.
- One computer can try 20 wrong passwords in 5 minutes, on all accounts together.
- HTTPS is built in: two lines in `.env` turn it on.
