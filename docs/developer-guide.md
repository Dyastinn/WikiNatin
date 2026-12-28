# Developer guide

For anyone who wants to change WikiNatin. You need to know C# and a little HTML and SQL. After this page you can find the code of any screen and change it.

To start the app and the tests, see [Develop](../README.md#develop).

## Words

- **Space:** the top level, such as "Network".
- **Section:** a folder in a space or in another section.
- **Page:** a document. Every save makes a new **revision**.
- **Item:** a section or a page. In the database both are a **node**.
- **Role:** a group of users. A **grant** gives a role a **level** on a space, section or page: view, edit or manage.
- **Private:** access from above stops at this section or page. The app calls it **Limited**.
- **Admin:** the role that can do everything.

## Where things are

Take the address of a screen, such as `/sections/rename/5`. The first word is nearly always the feature and the second one the action, so its code is in `src/WikiNatin.Web/Features/Sections/Rename/`. If it isn't, search for `@page "/sections/rename`. All addresses are in [design/user-flow.md](design/user-flow.md#addresses).

| Looking for | Place |
| --- | --- |
| A screen and what it does | `Features/<Feature>/<Action>/` |
| What several screens or features use | `Features/<Feature>/Shared/` |
| The sidebar, the path above a title, lists of items | `Features/Navigation/` |
| Buttons, fields, icons, the layout | `Features/Shared/` |
| The words people see | `Features/<Feature>/<Feature>Text.resx`, such as `SectionsText.resx` |
| Tables | `src/WikiNatin.Data/Content/` and `Access/` |
| Who is signed in, email, security headers | `Infrastructure/` |
| Styles and scripts | `wwwroot/css/` and `wwwroot/js/` |
| Tests of a feature | `tests/WikiNatin.IntegrationTests/<Feature>/` |

In Development, `/styleguide` shows every button, field and list, so you can pick one instead of making it again.

## How one request goes through the code

Someone types a new name for a section and presses Save. The browser sends the form to `/sections/rename/5`.

1. **Before the page.** `Program.cs` lists what every request goes through. `CookieCheck` reads who is signed in, with their roles as they are now. Someone who isn't signed in goes to the sign-in page.
2. **The page,** `Rename.cshtml.cs`. `OnPostAsync` looks whether the form is filled in well. The rules are in `SectionForm.cs`. Then it makes a `RenameSectionCommand` and gives it to the handler.
3. **The handler,** `RenameSection.cs`. It first calls `RequireAccessHandler`, which stops the request when this person may not edit the section. Then it changes the row in the database.
4. **The answer.** The page sets a short message and sends the browser to the section.

Every screen works like this. A page never uses the database itself. A handler does one thing: a **query** reads and a **command** changes something. There is no layer in between, so "Go to definition" always leads to the code that runs.

## Make a small change, step by step

The example: show on a section when it was made. It needs no change to the database, because `nodes` already has `created_at`.

1. **Read it.** The section comes from `Features/Sections/Shared/Queries/GetSection.cs`. Add the field to the record, and fill it in:

   ```csharp
   public record SectionDetails(
       long Id, long SpaceId, string SpaceName, bool CanViewSpace, long? ParentId, string Title,
       DateTimeOffset? CreatedAt);
   ```

   ```csharp
   node.Title,
   node.CreatedAt))
   ```

2. **Write the words** in `Features/Sections/SectionsText.resx`. The name starts with the feature:

   ```xml
   <data name="Sections.MadeOn" xml:space="preserve">
     <value>Made on</value>
   </data>
   ```

3. **Show it** in `Features/Sections/View/View.cshtml`, under the title:

   ```razor
   @if (Model.Section.CreatedAt is not null)
   {
       <p class="page-note">@Text["Sections.MadeOn"] <wiki-time value="Model.Section.CreatedAt.Value" /></p>
   }
   ```

4. **Test it** in `tests/WikiNatin.IntegrationTests/Sections/ChangeSectionsTests.cs`:

   ```csharp
   [Fact]
   public async Task Section_shows_when_it_was_made()
   {
       var wifi = await app.CreateSectionAsync(space, "Wi-Fi");

       Assert.Contains("Made on <time", await client.GetStringAsync($"/sections/{wifi}"));
   }
   ```

5. **Run** `dotnet run --project src/WikiNatin.Web` and look at it. Then run `tests/run.sh`, which picks the tests that your change can break.

## Add an action

Such as a new button that does something with a section. Copy the folder `Sections/Rename/`, because it has every part:

1. A folder with the name of the action, with the page (`.cshtml` and `.cshtml.cs`) and a file for the command and its handler.
2. The full address after `@page`.
3. In the handler: `RequireAccessHandler` first. In [design/permissions.md](design/permissions.md) you find the level it needs.
4. The handler in `SectionServices.cs`. Without that, the page gives an error when it opens.
5. The link or button on the screen where people need it.
6. Tests: it works, wrong input is refused, and someone without access gets a 404.

`ChangeAccessTests` fails until the new form is in its list. That is on purpose: nobody can forget to test the access.

For a new feature, make a folder next to the others with its own `<Feature>Services.cs` and `<Feature>Text.resx`, and add it to `Program.cs`.

## Change the database

1. Change the class in `src/WikiNatin.Data/`, and its `...Configuration.cs` next to it.
2. Make a migration. The tool comes with the repository:

   ```bash
   dotnet tool restore
   dotnet ef migrations add AddSomething --project src/WikiNatin.Data --startup-project src/WikiNatin.Web
   ```

3. Read what it made. A new column on a table with data needs a value for the rows that exist.
4. Update [design/schema.md](design/schema.md).

The first migration, `InitialCreate`, has all tables. Our own SQL is next to it: `InitialCreate.Access.cs`, `InitialCreate.Search.cs` and `InitialCreate.SpellingVariants.cs`. To change a function, copy it into a new migration with `CREATE OR REPLACE FUNCTION`.

The app runs new migrations by itself when it starts. Never change a migration that is already in a release.

## When a test about the architecture fails

The tests in `tests/WikiNatin.Tests/Architecture/` check the [rules of the code](design/architecture.md#rules-that-a-test-checks). The message says which file uses what. Almost always, the code should change. When a rule is really wrong for your case, change the rule, its test and the document in the same commit, and say why.

## The hardest parts

Read these slowly, and run their tests after each change:

| Part | Where | Why it is hard | Tests |
| --- | --- | --- | --- |
| Who can open what | The functions `access_...` in the migrations, explained in [design/permissions.md](design/permissions.md) | A mistake shows private pages to others | `Permissions` |
| Misspelled words in a search | `Search/Results/SearchWordsReader.cs`, explained in [design/search.md](design/search.md) | One long SQL query | `Search` |
| Copy and move | `Sections/Copy/CopyItem.cs`, `Sections/Move/MoveItem.cs` | Two people can do it at the same moment, so the order of locks matters | `Sections` |
| Cleaning the text of a page | `Pages/Shared/PageContentReader.cs` | It keeps scripts out of pages | `PageContentReaderTests` |
| The PDF export | `wwwroot/js/export-pdf.js` | It lays out a page again, in the browser | By hand |

## What every change needs

- **Access** is checked on every way to show or change content ([design/permissions.md](design/permissions.md)).
- **Security:** go through the [checklist](design/security.md#checklist-for-each-feature).
- **Tests** in the same commit ([design/testing.md](design/testing.md)).
- **Plain words** on the screen, in the `.resx` file and never in the code.
- **Every screen size** from 320 pixels wide, the keyboard alone, and a label for every field ([design/ui.md](design/ui.md)).
- **Speed:** a page opens in less than 300 ms with 5,000 pages in the wiki.
