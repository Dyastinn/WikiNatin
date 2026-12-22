# Step 03: Razor Pages, layout and home page
Milestone: 1
Features: F-01

## Goal
The home page shows the WikiNatin name and tagline, inside a header and footer that every later page will share.

## Concepts to learn first
- **Razor Page:** a `.cshtml` file that is HTML plus C#. `@page` on the first line makes it a page with its own address. The server runs the C# and sends plain HTML to the browser.
- **`@`:** switches from HTML to C#. `@DateTime.Now.Year` prints the year. `@{ ... }` runs code without printing anything.
- **The address comes from the file's place.** Our pages live under `Features/`, not the default `Pages/`, so each feature keeps its files together:

  | File | Address |
  | --- | --- |
  | `Features/Index.cshtml` | `/` |
  | `Features/About.cshtml` | `/about` |
  | `Features/Spaces/Index.cshtml` | `/spaces` |

- **Layout:** the HTML around every page, such as the header and footer. `@RenderBody()` marks where each page's own content goes.
- **Files that start with `_`:** helpers, not pages, so they have no address.
  - `_ViewStart.cshtml` runs before every page. Ours chooses the layout.
  - `_ViewImports.cshtml` holds settings shared by all pages.
- **`wwwroot/`:** files sent to the browser as they are, such as CSS. `wwwroot/css/base.css` has the address `/css/base.css`.
- **CSS variable:** a named value. Define it once as `--color-accent: #1d4ed8;` and use it as `var(--color-accent)`.

### Example: a page
`Features/About.cshtml` would look like this. It has no `<html>`, header or footer, because the layout adds them.

```cshtml
@page
@{
    ViewData["Title"] = "About";
}

<h1>About</h1>
<p>A wiki for the team.</p>
```

`ViewData["Title"]` passes the title up to the layout.

## Tasks
Paths are inside `src/WikiNatin.Web/`.

- [x] Replace `Program.cs` with:
  ```csharp
  var builder = WebApplication.CreateBuilder(args);

  // Turn on Razor Pages and look for them under Features/.
  builder.Services.AddRazorPages(options => options.RootDirectory = "/Features");

  var app = builder.Build();

  app.UseStaticFiles();   // serve wwwroot/
  app.MapRazorPages();    // give each page its address

  app.Run();
  ```
- [ ] Create `Features/_ViewImports.cshtml`. The second line turns on Tag Helpers, which add server features to HTML tags.
  ```cshtml
  @namespace WikiNatin.Web.Features
  @addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers
  ```
- [ ] Create `Features/_ViewStart.cshtml`:
  ```cshtml
  @{
      Layout = "_Layout";
  }
  ```
- [ ] Create `Features/Shared/_Layout.cshtml`:
  ```cshtml
  <!DOCTYPE html>
  <html lang="en">
  <head>
      <meta charset="utf-8">
      <meta name="viewport" content="width=device-width, initial-scale=1">
      <title>@ViewData["Title"] - WikiNatin</title>
      <link rel="stylesheet" href="~/css/tokens.css" asp-append-version="true">
      <link rel="stylesheet" href="~/css/base.css" asp-append-version="true">
  </head>
  <body>
      <header>
          <a href="/">WikiNatin</a>
      </header>
      <main>
          @RenderBody()
      </main>
      <footer>
          Para sa mga susunod
      </footer>
  </body>
  </html>
  ```
  `asp-append-version` changes the file's address whenever its content changes, so browsers never show old CSS.
- [ ] Create `wwwroot/css/tokens.css`:
  ```css
  :root {
      --color-bg: #ffffff;
      --color-text: #1f2937;
      --color-muted: #4b5563;
      --color-border: #e5e7eb;
      --color-accent: #1d4ed8;

      --space-1: 4px;
      --space-2: 8px;
      --space-4: 16px;
      --space-6: 24px;

      --font-body: system-ui, sans-serif;
      --text-body: 14px;
  }
  ```
- [ ] Create `wwwroot/css/base.css`. Colors and spacing use only the variables from `tokens.css`:
  ```css
  body {
      margin: 0;
      background: var(--color-bg);
      color: var(--color-text);
      font-family: var(--font-body);
      font-size: var(--text-body);
  }

  a {
      color: var(--color-accent);
  }

  header {
      padding: var(--space-4) var(--space-6);
      border-bottom: 1px solid var(--color-border);
  }

  main {
      padding: var(--space-6);
  }

  footer {
      padding: var(--space-4) var(--space-6);
      border-top: 1px solid var(--color-border);
      color: var(--color-muted);
  }
  ```
- [ ] Create `Features/Index.cshtml`, the home page:
  ```cshtml
  @page
  @{
      ViewData["Title"] = "Home";
  }

  <h1>WikiNatin</h1>
  <p>Para sa mga susunod</p>
  ```
- [ ] Update `HomePageTests.cs` as described under Tests.

To see changes as you save, run `dotnet watch --project src/WikiNatin.Web` from the repo root. Stop it with `Ctrl+C`.

## Tests
Both are page tests.

- Rename `Home_page_answers` to `Home_page_shows_name_and_tagline`. It checks for status 200, and that the HTML contains the name and the tagline.
  - The page is now full HTML, so check for a part of it: `Assert.Contains("<h1>WikiNatin</h1>", text);` and `Assert.Contains("<p>Para sa mga susunod</p>", text);`
  - Also check that the layout is used, by looking for the header link: `Assert.Contains("<a href=\"/\">WikiNatin</a>", text);`
- Add `Css_files_are_served`: each CSS file returns status 200.
  - `[Theory]` runs one test several times, once for each `[InlineData]`:
    ```csharp
    [Theory]
    [InlineData("/css/tokens.css")]
    [InlineData("/css/base.css")]
    public async Task Css_files_are_served(string path)
    {
        // Arrange
        await using var application = new WebApplicationFactory<Program>();
        var client = application.CreateClient();

        // Act
        var response = await client.GetAsync(path);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
    ```

## Done when
- [ ] The home page shows the name and tagline, with the header above and the footer below.
- [ ] Changing `--color-accent` in `tokens.css` changes the header link's color. Change it back afterwards.
- [ ] `dotnet test` shows 3 passed.
- [ ] Removing `app.UseStaticFiles();` makes the CSS tests fail. Put it back afterwards.

## Commit
```bash
git add .
git commit -m "Add layout and home page (step 03)"
```
