# Roadmap

What is still to do. What changed is in the [changelog](../CHANGELOG.md).

## Before 1.0

- [ ] **The first real install.** WikiNatin runs on the server of the first team, with their first pages in it. That means:
  - People open it at its own address with HTTPS, and can sign in.
  - It starts by itself after the server restarts.
  - Daily backups are on and are copied to another computer, and one was restored somewhere else.

## Checklist for a release

- [ ] All tests pass on GitHub, also the installs with Docker, on Ubuntu and on Windows.
- [ ] A new install works by following the guide on a computer that never had it.
- [ ] An upgrade from the version before works, and keeps the data.
- [ ] The files in `wwwroot/lib/` have no known security problem.
- [ ] The version is changed in `Directory.Build.props`, and `CHANGELOG.md` has a part for it.
- [ ] Then the tag, such as `git tag v1.0.0 && git push origin v1.0.0`. It runs all tests again, and publishes the image and the packages (`.github/workflows/release.yml`).

## Maintenance

- **Every month:** update the NuGet packages and the files in `wwwroot/lib/`. A security fix goes out as soon as possible.
- **Every three months:** restore a backup, to see that it works.
- **November 2027:** .NET 12 comes out. Upgrade once, before the support of .NET 10 ends in November 2028.
- **A bug** gets a test that would have found it.

## Ideas for later

In no order. A new idea goes here first.

- Tests in a real browser (Playwright) for what only a browser does: typing in the editor, pasting and dragging
- Give roles by the groups at the company login (D23)
- The screens in Tagalog
- What changed between two versions of a page
- Emails about replies, and watching a page
- Links between pages, and a list of what links to a page
- Spaces that people can read without signing in
- Import from BookStack
- An API for other programs
- A page for an Admin to rename and merge tags
- SQL Server as the database, if a company needs it (D21)
