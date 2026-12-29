# The guide site

Makes <https://dyastinn.github.io/WikiNatin>: what WikiNatin is for, two example spaces, and the install guides. It fills an empty WikiNatin through its own forms, and saves every page that the user "Guest" sees as a file. So the site always looks like the app. A guest sees every button, but there is no server behind them, so they are gray. Only light or dark works, in Account settings. It isn't part of what people install.

## Change a text

- **The install guides** come from `docs/`. Change them there.
- **The rest** is in `Content/`. A folder is a space, a folder in it a section, and a file a page. The number in front is only for the order.

A page starts with its title. Below it can be `Author`, `Tags`, `Files`, `Pinned` and `Comment` lines, then an empty line and the text. A link to another page starts with `/guide/`, then its address on the site.

The people and the company are made up. Keep it that way: no real names, addresses or phone numbers.

## See it on your computer

You need an **empty** WikiNatin. This makes one next to your own, and deletes it afterwards:

```bash
WIKINATIN_PORT=8091 POSTGRES_PORT=5434 docker compose -p guide up -d --build --wait
dotnet run --project tools/GuideSite -- http://localhost:8091 . site/WikiNatin /WikiNatin
docker compose -p guide down -v
```

Then show the folder `site` with any small web server, such as `python3 -m http.server -d site`, and open <http://localhost:8000/WikiNatin/>.

It stops with an error when a link leads nowhere.

## The files

| File | What it does |
| --- | --- |
| `Content.cs`, `InstallGuide.cs` | Read the texts |
| `PageText.cs` | Turns Markdown into what the editor makes |
| `WikiFiller.cs` | Makes the people, spaces and pages in the wiki |
| `SiteWriter.cs` | Saves the pages, changes the links and adds the note |
| `GuestView.cs` | Turns off what needs a server |
| `Assets/` | The style of the note and of what is off, and the script for light or dark |

The pictures in `Content/1 About WikiNatin/images` are made by hand. Make new ones when the app looks different.
