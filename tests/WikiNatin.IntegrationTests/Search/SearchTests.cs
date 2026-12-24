using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Search;

public class SearchTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private long network;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        network = await app.CreateSpaceAsync("Network");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Title_comes_before_text_however_often_the_text_says_it()
    {
        await AddAsync("Printers", string.Concat(Enumerable.Repeat("<p>router router router</p>", 50)));
        await AddAsync("Old router", "<p>Nothing else</p>");
        await AddAsync("Cables", "<p>Blue</p>");

        Assert.Equal(["Old router", "Printers"], await SearchAsync(admin, "ROUTER"));
    }

    [Theory]
    [InlineData("wifi password", "Reset")] // In any order, in the title or the text.
    [InlineData("password reset", "Reset")]
    [InlineData("\"the password\"", "Reset")] // Next to each other.
    [InlineData("\"password the\"")]
    [InlineData("the -password", "Cables")]
    [InlineData("blue or password", "Cables", "Reset")]
    [InlineData("nag-login", "Cables")]
    [InlineData("login", "Cables")]
    [InlineData("username", "Reset")] // Written as username/password.
    [InlineData("username/password", "Reset")]
    [InlineData("nofollow", "Cables")] // After <script>, which Postgres would skip.
    [InlineData("10.0.0.1", "Cables")]
    [InlineData("ñandú", "Cables")]
    [InlineData("pass wif", "Reset")] // The beginning of a word.
    [InlineData("word")] // Not another part of it.
    [InlineData("pa")] // And not from only two letters.
    public async Task Finds_pages_with_all_the_words(string words, params string[] titles)
    {
        await AddAsync("Reset", "<p>Change the password of the wifi.</p><ul><li>username/password</li></ul>");
        await AddAsync("Cables", "<p>The blue ones. Nag-login sa 10.0.0.1, Ñandú.</p><pre><code>&lt;script&gt; nofollow</code></pre>");

        Assert.Equal(titles, (await SearchAsync(admin, words)).Order());
    }

    // People describe a problem in a whole sentence, and one word that no page has must not hide the right page.
    [Theory]
    [InlineData("Request for the printer zzz", "Printer stops", "Scanner")] // The one with a rarer word and in the title first.
    [InlineData("hindi po gumagana yung printer", "Printer stops")]
    [InlineData("pinter zzz", "Printer stops")] // Also misspelled.
    [InlineData("the inclusion of paper", "Scanner")] // Means the same as "include".
    [InlineData("printer zzz -jam")] // Left out stays left out.
    [InlineData("\"the scanner\" zzz")] // In quotes, exactly this.
    [InlineData("zzz yyy")]
    public async Task Without_a_page_with_all_the_words_it_shows_the_closest(string words, params string[] titles)
    {
        await AddAsync("Printer stops", "<p>Take out the jam.</p>");
        await AddAsync("Scanner", "<p>Include the paper for the request.</p>");
        await AddAsync("Cables", "<p>The blue ones</p>");

        var html = await GetAsync(admin, words);

        Assert.Equal(titles, GetTitles(html).Take(Math.Max(titles.Length, 1)));
        Assert.Equal(titles.Length > 0, html.Contains("No page has all these words. These come closest:"));
        Assert.Equal(titles.Length > 0, html.Contains("<mark>"));
    }

    [Fact]
    public async Task Closest_pages_are_not_shown_when_one_has_all_the_words()
    {
        await AddAsync("Printer stops", "<p>Take out the jam.</p>");
        await AddAsync("Printer list", "<p>All of them</p>");

        var html = await GetAsync(admin, "printer jam");

        Assert.Equal(["Printer stops"], GetTitles(html));
        Assert.DoesNotContain("come closest", html);
    }

    [Fact]
    public async Task Only_the_newest_version_is_found()
    {
        var page = await AddAsync("Reset", "<p>Press the red button</p>");
        await admin.SubmitFormAsync(
            $"/pages/edit/{page}", ("Form.Title", "Restart"), ("Form.Html", "<p>Press the green button</p>"), ("RevisionNumber", "1"));

        Assert.Empty(await SearchAsync(admin, "red"));
        Assert.Empty(await SearchAsync(admin, "reset"));
        Assert.Equal(["Restart"], await SearchAsync(admin, "green"));
        Assert.Equal(["Restart"], await SearchAsync(admin, "restart"));
    }

    [Fact]
    public async Task Copied_page_is_found()
    {
        var page = await AddAsync("Reset", "<p>Press the button</p>");

        await admin.SubmitFormAsync($"/sections/copy/{page}", ("Form.Name", "Restart"));

        Assert.Equal(["Reset", "Restart"], await SearchAsync(admin, "button"));
        Assert.Equal(["Restart"], await SearchAsync(admin, "restart"));
    }

    [Fact]
    public async Task Hidden_pages_are_not_found_and_not_counted()
    {
        var cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        var role = await AddRoleAsync("Cora");
        var vault = await app.CreateSectionAsync(network, "Vault");
        await ReadAsync(db => db.Nodes.Where(node => node.Id == vault)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)));
        var secret = await AddAsync("Secret", "<p>router</p>", vault);
        await AddAsync("Open", "<p>router</p>");
        await AddAsync("Bonus", "<p>router</p>", space: await app.CreateSpaceAsync("Payroll"));

        var html = await GetAsync(cora, "router");
        Assert.Contains("No page has these words.", html);
        Assert.DoesNotContain("pages</p>", html);
        Assert.Contains("No page has these words.", await GetAsync(cora, "router zzz")); // Nor as the closest.

        await app.GiveAsync(role, AccessPlace.ForSpace(network), AccessLevel.View);
        html = await GetAsync(cora, "router");
        Assert.Equal(["Open"], GetTitles(html));
        Assert.Contains(">1 page<", html);
        Assert.Equal(["Open"], await SearchAsync(cora, "router zzz"));

        // The way to it is shown, as in "Shared with you", also when only the page itself is open.
        await app.GiveAsync(role, AccessPlace.ForNode(secret), AccessLevel.View);
        html = await GetAsync(cora, "router");
        Assert.Equal(["Open", "Secret"], GetTitles(html));
        Assert.Contains("Network › Vault", html);
        Assert.Contains(">2 pages<", html);

        Assert.Equal(3, (await SearchAsync(admin, "router")).Count);
    }

    [Fact]
    public async Task Search_inside_a_space_stays_there_until_you_leave_it()
    {
        var wifi = await app.CreateSectionAsync(network, "Wi-Fi");
        var page = await AddAsync("Reset", "<p>button</p>", wifi);
        var office = await app.CreateSpaceAsync("Office & co");
        await AddAsync("Elevator", "<p>button</p>", space: office);

        foreach (var address in new[] { $"/spaces/{network}", $"/sections/{wifi}", $"/pages/{page}", $"/access?item={page}" })
        {
            var inside = await admin.GetStringAsync(address);
            Assert.Contains("<span>Network</span>", inside);
            Assert.Contains("aria-label=\"Search in Network\"", inside);
            Assert.Matches("<a [^>]*aria-label=\"Search all spaces\"[^>]* href=\"/search\"", inside); // The X.
            Assert.Contains($"name=\"space\" value=\"{network}\"", inside);
        }

        Assert.DoesNotContain("name=\"space\"", await admin.GetStringAsync("/"));

        var html = WebUtility.HtmlDecode(await admin.GetStringAsync($"/search?q=button&space={network}"));
        Assert.Equal(["Reset"], GetTitles(html));
        Assert.Contains("1 page in Network", html);
        Assert.Contains($"name=\"space\" value=\"{network}\"", html); // The next search stays there too.

        Assert.Matches("<a [^>]*aria-label=\"Search all spaces\"[^>]* href=\"/search\\?q=button\"", html);
        var everywhere = Regex.Match(html, "href=\"(/search[^\"]*)\">Search all spaces").Groups[1].Value;
        html = await admin.GetStringAsync(everywhere);
        Assert.Equal(["Elevator", "Reset"], GetTitles(html).Order());
        Assert.DoesNotContain("name=\"space\"", html);

        html = WebUtility.HtmlDecode(await admin.GetStringAsync($"/search?q=reset&space={office}"));
        Assert.Contains("No page in Office & co has these words.", html);
        Assert.Contains("Search all spaces", html);
    }

    [Fact]
    public async Task Next_page_stays_in_the_space()
    {
        for (var number = 1; number <= 21; number++)
        {
            await AddAsync($"Printer {number:00}", "<p>Hi</p>");
        }

        await AddAsync("Printer 99", "<p>Hi</p>", space: await app.CreateSpaceAsync("Office"));

        var html = WebUtility.HtmlDecode(await admin.GetStringAsync($"/search?q=printer&space={network}"));
        Assert.Contains("21 pages in Network", html);
        var next = Regex.Match(html, "href=\"(\\?p=2[^\"]*)\"").Groups[1].Value;
        Assert.Equal(["Printer 21"], GetTitles(await admin.GetStringAsync("/search" + next)));
    }

    // Not even the name of a space someone can't open.
    [Fact]
    public async Task Hidden_space_can_not_be_searched()
    {
        var cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        var role = await AddRoleAsync("Cora");
        var page = await AddAsync("Reset", "<p>button</p>");
        await AddAsync("Other", "<p>button</p>");

        foreach (var space in new[] { network, 999 })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/search?q=button&space={space}")).StatusCode);
        }

        // With only one page open, that is what a search there finds.
        await app.GiveAsync(role, AccessPlace.ForNode(page), AccessLevel.View);
        var html = await cora.GetStringAsync($"/search?q=button&space={network}");
        Assert.Equal(["Reset"], GetTitles(html));
        Assert.Contains("1 page in Network", html);
    }

    [Theory]
    [InlineData("/pages/delete/{page}")]
    [InlineData("/sections/delete/{section}")]
    [InlineData("/spaces/delete/{space}")]
    public async Task Deleted_pages_are_not_found(string address)
    {
        var section = await app.CreateSectionAsync(network, "Wi-Fi");
        var page = await AddAsync("Reset", "<p>button</p>", section);
        Assert.Single(await SearchAsync(admin, "button"));

        await admin.SubmitFormAsync(address
            .Replace("{page}", $"{page}").Replace("{section}", $"{section}").Replace("{space}", $"{network}"));

        Assert.Empty(await SearchAsync(admin, "button"));
    }

    [Fact]
    public async Task Shows_20_at_a_time()
    {
        for (var number = 1; number <= 23; number++)
        {
            await AddAsync($"Printer & co {number:00}", "<p>Hi</p>");
        }

        var html = await GetAsync(admin, "printer & co");
        Assert.Equal(20, GetTitles(html).Count);
        Assert.Contains(">23 pages<", html);

        var next = Regex.Match(html, "href=\"(\\?p=2[^\"]*)\"").Groups[1].Value;
        var second = WebUtility.HtmlDecode(await admin.GetStringAsync("/search" + next));
        Assert.Equal(["Printer & co 21", "Printer & co 22", "Printer & co 23"], GetTitles(second));

        // After the last page, and before the first.
        Assert.Equal(20, GetTitles(await admin.GetStringAsync("/search?q=printer&p=99")).Count);
        Assert.Equal(20, GetTitles(await admin.GetStringAsync("/search?q=printer&p=-1")).Count);
    }

    [Theory]
    [InlineData("!!! ??? &|():*'\\")]
    [InlineData("\"")]
    [InlineData("a\0b")]
    [InlineData("%00")]
    [InlineData("'; DROP TABLE nodes; --")]
    [InlineData("😀")]
    [InlineData("-")]
    [InlineData("-\"")]
    [InlineData("or ")]
    [InlineData("/")]
    public async Task Strange_words_give_no_error(string words)
    {
        Assert.Empty(await SearchAsync(admin, words));
        Assert.Empty(await SearchAsync(admin, string.Concat(Enumerable.Repeat(words, 300)))); // Cut somewhere.
    }

    [Fact]
    public async Task Without_words_it_asks_for_some()
    {
        foreach (var address in new[] { "/search", "/search?q=", "/search?q=%20", "/search?q=&p=x" })
        {
            Assert.Contains("Type one or more words", await admin.GetStringAsync(address));
        }
    }

    [Fact]
    public async Task Words_and_titles_are_shown_as_text()
    {
        await AddAsync("<script>alert(1)</script>", "<p>Hi</p>");

        var html = await admin.GetStringAsync($"/search?q={Uri.EscapeDataString("<script>alert(1)</script>")}");

        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("value=\"&lt;script&gt;alert(1)&lt;/script&gt;\"", html);
        Assert.Contains(
            "<span class=\"row-title\">&lt;script&gt;alert(1)&lt;/script&gt;", WithoutMarks(html));
    }

    [Fact]
    public async Task Found_words_are_marked_with_the_text_around_them()
    {
        await AddAsync("Old router", $"<p>{Filler(200)}</p><p>Turn the Router off, then on.</p><p>{Filler(200)}</p>");

        var html = await GetAsync(admin, "router");

        Assert.Contains("<span class=\"row-title\">Old <mark>router</mark>", html);
        var snippet = GetSnippet(html);
        Assert.Contains("Turn the <mark>Router</mark> off, then on.", snippet);
        Assert.InRange(snippet.Length, 50, 500);

        // Two words far apart show both places. Without a match in the text, it shows how the text begins.
        await AddAsync("Notes", $"<p>first {Filler(100)} second</p>");
        Assert.Matches("<mark>first</mark>.* … .*<mark>second</mark>", GetSnippet(await GetAsync(admin, "first second")));
        Assert.StartsWith("first filler", GetSnippet(await GetAsync(admin, "notes")));
    }

    [Fact]
    public async Task Html_shown_in_a_page_is_text_in_the_results()
    {
        await AddAsync("Example <b>", "<p>Write &lt;script&gt;alert(1)&lt;/script&gt; or C:\\temp\\log as username/password &amp; go</p>");

        var html = await admin.GetStringAsync("/search?q=alert%20temp%20password");

        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains(
            "Write &lt;script&gt;<mark>alert</mark>(1)&lt;/script&gt; or C:\\<mark>temp</mark>\\log as username/<mark>password</mark>",
            html);
        Assert.Contains("Example &lt;b&gt;", html);
    }

    // The characters that say where a found word is.
    [Fact]
    public async Task Special_characters_in_a_page_mark_nothing()
    {
        await AddAsync("Odd", "<p>\uE004fake\uE005 \uE002b\uE003 router</p>");

        var snippet = GetSnippet(await admin.GetStringAsync("/search?q=router"));

        Assert.Contains("fake", snippet);
        Assert.DoesNotContain("<mark>fake", snippet);
        Assert.DoesNotContain("<b>", snippet);
        Assert.Contains("<mark>router</mark>", snippet);
    }

    // Postgres takes about 1 MB of different words for one page.
    [Fact]
    public async Task Page_with_too_many_words_can_be_saved_and_its_beginning_found()
    {
        var text = string.Join(' ', Enumerable.Range(0, 90_000).Select(number => string.Concat(
            $"{number:00000}".Select(digit => "абвгдежзик"[digit - '0'])))); // Two bytes for each letter.

        await AddAsync("Long list", $"<p>router {text}</p>");

        Assert.Equal(["Long list"], await SearchAsync(admin, "router"));
        Assert.Equal(["Long list"], await SearchAsync(admin, "list"));
    }

    // Both ways: a wrong search finds the right page, and a right search finds the page with the mistake.
    [Theory]
    [InlineData("paano", "pano")]
    [InlineData("pano", "paano")]
    [InlineData("nag-login", "naglogin")]
    [InlineData("naglogin", "nag-login")]
    [InlineData("Wi-Fi", "wifi")]
    [InlineData("wifi", "wi-fi")]
    [InlineData("password", "pasword")]
    [InlineData("password", "passwrod")]
    [InlineData("receive", "recieve")]
    [InlineData("printer", "pinter")]
    [InlineData("print", "prnt")]
    [InlineData("printer", "prnt")] // The beginning of a word, misspelled.
    [InlineData("printing", "priint")]
    [InlineData("connection", "conenct")]
    [InlineData("empleyado", "empleyedo")]
    [InlineData("connection", "conection")]
    [InlineData("contraseña", "contrasena")]
    public async Task Misspelled_words_are_found(string inPage, string typed)
    {
        await AddAsync("In the text", $"<p>Dito: {inPage} po</p>");
        await AddAsync($"The {inPage} title", "<p>Hi</p>");
        await AddAsync("Other", "<p>Something else</p>");

        var html = await GetAsync(admin, typed);

        Assert.Equal([$"The {inPage} title", "In the text"], GetTitles(html));
        Assert.Matches("<small class=\"row-preview row-snippet\">[^/]*<mark>", html);
    }

    [Theory]
    [InlineData("date", "rate")] // Other words that look a bit alike.
    [InlineData("server", "several")]
    [InlineData("textbook", "test")]
    [InlineData("private", "prixt")]
    [InlineData("potential", "port")]
    [InlineData("2025", "2026")]
    [InlineData("room12", "room13")]
    [InlineData("paano", "\"pano\"")] // Quotes: exactly this.
    [InlineData("router", "\"rout\"")]
    public async Task Other_words_are_not_found(string inPage, string typed)
    {
        await AddAsync("Page", $"<p>{inPage}</p>");

        Assert.Empty(await SearchAsync(admin, typed));
    }

    [Fact]
    public async Task Word_that_is_on_a_page_does_not_find_longer_words_that_look_like_it()
    {
        await AddAsync("Reset", "<p>Hi</p>");
        await AddAsync("Restart", "<p>Hi</p>");

        Assert.Equal(["Reset"], await SearchAsync(admin, "reset"));
    }

    [Fact]
    public async Task Word_as_typed_comes_first_and_minus_leaves_out_only_that_word()
    {
        await AddAsync("A", "<p>paano paano paano paano</p>");
        await AddAsync("B", "<p>pano</p>");
        await AddAsync("C", "<p>panos</p>");

        Assert.Equal("B", (await SearchAsync(admin, "pano"))[0]);
        Assert.Equal("A", (await SearchAsync(admin, "paano"))[0]);
        Assert.Equal(["A"], await SearchAsync(admin, "paano -pano"));
        Assert.Equal(["A"], await SearchAsync(admin, "\"paano\" or nothinghere"));
    }

    // Many people saving new words at once.
    [Fact]
    public async Task Pages_with_the_same_new_words_can_be_saved_at_once()
    {
        var spaces = new List<long>();
        for (var number = 0; number < 6; number++)
        {
            spaces.Add(await app.CreateSpaceAsync($"Space {number}"));
        }

        await Task.WhenAll(spaces.Select(async (space, index) =>
        {
            var words = Enumerable.Range(0, 300).Select(number => "salita" + (char)('a' + number / 26) + (char)('a' + number % 26));
            await AddAsync("Words", $"<p>{string.Join(' ', index % 2 == 0 ? words : words.Reverse())}</p>", space: space);
        }));

        Assert.Equal(6, (await SearchAsync(admin, "salitaaa")).Count);
    }

    // Goes back to before search, and updates again.
    [Fact]
    public async Task Update_also_finds_the_pages_that_were_there()
    {
        var page = await AddAsync("Reset", "<p>red</p>");
        await admin.SubmitFormAsync(
            $"/pages/edit/{page}", ("Form.Title", "Reset"), ("Form.Html", "<p>green</p>"), ("RevisionNumber", "1"));

        await ReadAsync(async db =>
        {
            await db.GetService<IMigrator>().MigrateAsync("AddUserPicture");
            await db.Database.MigrateAsync();
            return 0;
        });

        Assert.Equal(["Reset"], await SearchAsync(admin, "green"));
        Assert.Empty(await SearchAsync(admin, "red"));
        Assert.Equal(["Reset"], await SearchAsync(admin, "grean")); // Its words are in the list too.
    }

    private async Task<long> AddAsync(string title, string html, long? section = null, long? space = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<CreatePageHandler>().HandleAsync(
            new CreatePageCommand(space ?? network, title, html, app.AdminId, section), CancellationToken.None)).PageId;
    }

    // A role with this person in it, and no access yet.
    private Task<long> AddRoleAsync(string name) => ReadAsync(async db =>
    {
        var role = new Role { Name = "IT" };
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        var user = await db.Users.SingleAsync(user => user.Name == name);
        db.UserRoles.Add(new IdentityUserRole<long> { UserId = user.Id, RoleId = role.Id });
        await db.SaveChangesAsync();
        return role.Id;
    });

    private static async Task<IReadOnlyList<string>> SearchAsync(HttpClient client, string words) =>
        GetTitles(await GetAsync(client, words));

    private static async Task<string> GetAsync(HttpClient client, string words) =>
        WebUtility.HtmlDecode(await client.GetStringAsync($"/search?q={Uri.EscapeDataString(words)}"));

    private static IReadOnlyList<string> GetTitles(string html) =>
        [.. Regex.Matches(WithoutMarks(WebUtility.HtmlDecode(html)), "<span class=\"row-title\">([^<]*)<").Select(match => match.Groups[1].Value.Trim())];

    private static string WithoutMarks(string html) => html.Replace("<mark>", "").Replace("</mark>", "");

    private static string GetSnippet(string html) =>
        Regex.Match(html, "<small class=\"row-preview row-snippet\">(.*?)</small>", RegexOptions.Singleline).Groups[1].Value;

    private static string Filler(int words) => string.Join(' ', Enumerable.Repeat("filler", words));

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
