using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Pages;

namespace WikiNatin.IntegrationTests.Search;

public class VariantsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private const string Address = "/settings/search";

    private TestApp app = null!;
    private HttpClient admin = null!;
    private long space;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        space = await app.CreateSpaceAsync("Network");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Common_short_forms_are_there_from_the_start()
    {
        await AddAsync("Long", "<p>Hindi gumagana yung printer</p>");
        await AddAsync("Short", "<p>D gumagana ung printer</p>");
        await AddAsync("Other", "<p>Gumagana ang printer</p>");

        foreach (var words in new[] { "hindi", "d", "Di?", "yung", "ung", "iyong", "ung hindi gumagana" })
        {
            Assert.Equal((words, "Long Short"), (words, string.Join(' ', (await SearchAsync(words)).Order())));
        }

        Assert.Equal(["Short"], await SearchAsync("\"d\"")); // Quotes: exactly this.
        Assert.Contains("<mark>Hindi</mark>", await admin.GetStringAsync("/search?q=di"));
        Assert.StartsWith("hindi di d\nyung iyong ung\n", await GetListAsync());
    }

    [Fact]
    public async Task Tagalog_words_and_abbreviations_find_the_english_ones()
    {
        await AddAsync("One", "<p>The printer is broken. Ask the administrator.</p>");
        await AddAsync("Two", "<p>Sira ang printer, tawagan ang admin</p>");

        foreach (var words in new[] { "sira", "broken", "defective printer", "admin", "administrator sira" })
        {
            Assert.Equal((words, "One Two"), (words, string.Join(' ', (await SearchAsync(words)).Order())));
        }
    }

    // An Admin who changes one line sends the whole list back, so all of it must be valid. In two groups, a word would
    // find what belongs to neither meaning.
    [Fact]
    public async Task List_from_the_start_can_be_saved_and_has_each_word_once()
    {
        var list = await GetListAsync();
        var groups = list.Split('\n');

        var saved = await SaveAsync(list);

        Assert.Contains("Settings saved", await saved.Content.ReadAsStringAsync());
        Assert.Equal(list, await GetListAsync());
        Assert.True(groups.Length > 250);
        Assert.All(groups, group => Assert.InRange(group.Split(' ').Length, 2, 20));
        Assert.Empty(list.Split(' ', '\n').GroupBy(word => word).Where(same => same.Count() > 1).Select(same => same.Key));
    }

    [Fact]
    public async Task Update_adds_groups_but_keeps_what_an_admin_changed()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("AddSpellingVariants");
        Assert.DoesNotContain("sira", await GetListAsync());

        // Like an Admin did in the old version. The page of this version also needs newer tables.
        await db.SpellingVariants.ExecuteDeleteAsync();
        db.SpellingVariants.AddRange(
            new SpellingVariant { Words = ["sira", "wasak"] }, new SpellingVariant { Words = ["hindi", "di"] });
        await db.SaveChangesAsync();

        await migrator.MigrateAsync();

        var groups = (await GetListAsync()).Split('\n');
        Assert.Equal(["sira wasak", "hindi di"], groups[..2]);
        Assert.DoesNotContain("broken sira nasira defective", groups);
        Assert.Contains("administrator admin", groups);
    }

    [Fact]
    public async Task Any_word_in_a_group_finds_the_others_until_the_group_is_removed()
    {
        await AddAsync("One", "<p>elevator</p>");
        await AddAsync("Two", "<p>Lift</p>");
        await AddAsync("Three", "<p>e-lift</p>");

        var saved = await SaveAsync(" Elevator, LIFT = e-lift lift \r\n\r\n  \nhindi di\n");
        Assert.Contains("Settings saved", await saved.Content.ReadAsStringAsync());
        Assert.Equal("elevator lift e-lift\nhindi di", await GetListAsync());
        foreach (var word in new[] { "elevator", "lift", "e-lift" })
        {
            Assert.Equal((word, "One Three Two"), (word, string.Join(' ', (await SearchAsync(word)).Order())));
        }

        await SaveAsync("");
        Assert.Equal(["One"], await SearchAsync("elevator"));
    }

    [Theory]
    [InlineData("hindi di\nyung", "Only one: “yung”")]
    [InlineData("yung YUNG", "Only one: “yung YUNG”")]
    [InlineData("hindi <b>", "“<b>” can’t be used")]
    [InlineData("hindi d'", "“d'” can’t be used")]
    [InlineData("hindi -d", "“-d” can’t be used")]
    [InlineData("hindi d:*|x", "“d:*|x” can’t be used")]
    [InlineData("a b c d e f g h i j k l m n o p q r s t u", "Use up to 20 words")]
    [InlineData("a\0 b", "can't be saved")]
    public async Task Wrong_line_is_refused_and_nothing_changes(string text, string error)
    {
        var response = await admin.SubmitMultipartFormAsync(Address, ("Form.Groups", text));

        Assert.Contains(error, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.StartsWith("hindi di d\nyung iyong ung\n", await GetListAsync());
    }

    [Fact]
    public async Task Someone_else_who_saved_first_is_not_overwritten_without_asking()
    {
        var before = await GetVersionAsync();
        await SaveAsync("lift elevator");

        var refused = await SaveAsync("pc computer", before);

        var html = WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync());
        Assert.Contains("Someone else changed this list", html);
        Assert.Contains("pc computer</textarea>", html);
        Assert.Equal("lift elevator", await GetListAsync());

        // Now they know, so the form they got back replaces it.
        await SaveAsync("pc computer", GetVersion(html));
        Assert.Equal("pc computer", await GetListAsync());
    }

    [Fact]
    public async Task Of_two_saves_at_the_same_moment_only_one_counts()
    {
        var version = await GetVersionAsync();

        // Each in their own browser. In one, opening the form for the second save can use up the message of the first.
        var answers = await Task.WhenAll(
            SaveAsync("lift elevator", version), SaveAsync("pc computer", version, app.CreateClient()));

        var texts = await Task.WhenAll(answers.Select(answer => answer.Content.ReadAsStringAsync()));
        Assert.Single(texts, text => text.Contains("Settings saved"));
        Assert.Single(texts, text => text.Contains("Someone else changed this list"));
    }

    [Fact]
    public async Task Too_much_is_refused()
    {
        foreach (var (text, error) in new[]
        {
            (string.Join('\n', Enumerable.Range(0, 501).Select(number => $"a{number} b{number}")), "Use up to 500 lines."),
            (new string('a', 51) + " b", "can’t be used"),
            (new string('a', 50_001), "This list is too long."),
        })
        {
            var response = await SaveAsync(text);
            Assert.Contains(error, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        }
    }

    [Fact]
    public async Task Only_an_admin_can_open_and_change_it()
    {
        var cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora", allSpaces: AccessLevel.Manage));

        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync(Address)).StatusCode);
        var token = Regex.Match(
            await cora.GetStringAsync("/account"), "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;
        var post = await cora.PostAsync(Address, new FormUrlEncodedContent(
            [KeyValuePair.Create("Form.Groups", "x y"), KeyValuePair.Create("__RequestVerificationToken", token)]));

        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
        Assert.StartsWith("hindi di d\nyung iyong ung\n", await GetListAsync());
        Assert.Contains($"href=\"{Address}\"", await admin.GetStringAsync("/users"));
    }

    private async Task<HttpResponseMessage> SaveAsync(string text, string? version = null, HttpClient? browser = null) =>
        await (browser ?? admin).SubmitFormAsync(Address, ("Form.Groups", text), ("Version", version ?? await GetVersionAsync()));

    private async Task<string> GetVersionAsync() => GetVersion(await admin.GetStringAsync(Address));

    private static string GetVersion(string html) => Regex.Match(html, "name=\"Version\" value=\"([0-9A-F]+)\"").Groups[1].Value;

    // What is in the text box.
    private async Task<string> GetListAsync() => WebUtility.HtmlDecode(Regex.Match(
        await admin.GetStringAsync(Address), "<textarea[^>]*>\\s*(.*?)</textarea>", RegexOptions.Singleline).Groups[1].Value)
        .Replace("\r", "");

    private async Task AddAsync(string title, string html)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CreatePageHandler>().HandleAsync(
            new CreatePageCommand(space, title, html, app.AdminId, null), CancellationToken.None);
    }

    private async Task<IReadOnlyList<string>> SearchAsync(string words) =>
        [.. Regex.Matches(await admin.GetStringAsync($"/search?q={Uri.EscapeDataString(words)}"), "<span class=\"row-title\">([^<]*)<")
            .Select(match => match.Groups[1].Value.Trim())];
}
