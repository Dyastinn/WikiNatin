using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Tags;

// Cora has one role. It can edit Network, and view nothing else.
//
//   Network
//     Wi-Fi      section
//       Reset    page
//     Vault      private section
//       Codes    page
//     Cables     page
//   Payroll
//     Bonus      page
public class TagsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long network;
    private long wifi;
    private long reset;
    private long codes;
    private long cables;
    private long bonus;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        var role = await ReadAsync(async db =>
        {
            var added = new Role { Name = "IT" };
            db.Roles.Add(added);
            await db.SaveChangesAsync();
            var user = await db.Users.SingleAsync(user => user.Name == "Cora");
            db.UserRoles.Add(new IdentityUserRole<long> { UserId = user.Id, RoleId = added.Id });
            await db.SaveChangesAsync();
            return added.Id;
        });
        network = await app.CreateSpaceAsync("Network");
        wifi = await app.CreateSectionAsync(network, "Wi-Fi");
        reset = await app.CreatePageAsync(network, "Reset", wifi);
        var vault = await app.CreateSectionAsync(network, "Vault");
        codes = await app.CreatePageAsync(network, "Codes", vault);
        cables = await app.CreatePageAsync(network, "Cables");
        bonus = await app.CreatePageAsync(await app.CreateSpaceAsync("Payroll"), "Bonus");
        await ReadAsync(db => db.Nodes.Where(node => node.Id == vault)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)));
        await app.GiveAsync(role, AccessPlace.ForSpace(network), AccessLevel.Edit);
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Tag_brings_pages_of_different_spaces_together()
    {
        await SaveAsync(admin, reset, "VPN", "  new   office ");
        await SaveAsync(admin, bonus, " Vpn ");

        var page = await admin.GetStringAsync($"/pages/{bonus}");
        Assert.Equal(["VPN"], GetTags(page)); // The name it has already.
        Assert.Equal(["new office", "VPN"], GetTags(await admin.GetStringAsync($"/pages/{reset}")));
        var list = await admin.GetStringAsync(GetAddress(page));
        Assert.Contains("2 pages", list);
        Assert.Equal(["Network", "Payroll"], Regex.Matches(list, "<h2>([^<]+)</h2>").Select(match => match.Groups[1].Value));
        Assert.Equal(["Reset", "Bonus"], GetTitles(list));
        Assert.Contains("<small>Wi-Fi</small>", list);
    }

    [Fact]
    public async Task New_page_is_saved_with_its_tags()
    {
        var saved = await cora.SubmitFormAsync($"/pages/new/{network}",
            ("Form.Title", "Guest"), ("Form.Html", "<p>Hi</p>"), ("TagNames", "Wi-Fi"), ("TagNames", "wi-fi"), ("TagNames", " "));

        Assert.Equal(["Wi-Fi"], GetTags(await saved.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Tag_with_the_same_letters_written_differently_is_saved_once()
    {
        // The é as one character, and as an e with an accent after it.
        await SaveAsync(admin, reset, "Caf\u00E9", "Cafe\u0301");

        Assert.Equal(["Caf\u00E9"], await ReadAsync(db => db.Tags.Select(tag => tag.Name).ToListAsync()));
        Assert.Single(GetTags(await admin.GetStringAsync($"/pages/{reset}")));
    }

    [Fact]
    public async Task Wrong_tags_are_refused_and_nothing_is_saved()
    {
        await SaveAsync(admin, reset, "VPN");
        foreach (var wrong in new[]
        {
            new[] { new string('a', 26) },
            [.. Enumerable.Range(1, 11).Select(number => $"Tag {number}")],
            ["a\0b"],
            ["a\u0007b"],
            [new string('\u0958', 25)], // A Hindi letter that is saved as two characters.
            ["a\uFFFEb"], // Not a real character.
        })
        {
            var response = await SubmitAsync(admin, reset, wrong);

            Assert.Contains("up to 10 tags", await response.Content.ReadAsStringAsync());
            var added = await admin.SubmitMultipartFormAsync($"/pages/new/{network}",
                [("Form.Title", "Guest"), .. wrong.Select(name => ("TagNames", name))]);
            Assert.Contains("up to 10 tags", await added.Content.ReadAsStringAsync());
        }

        Assert.Equal(["VPN"], GetTags(await admin.GetStringAsync($"/pages/{reset}")));
        Assert.Equal(2, await ReadAsync(db => db.PageRevisions.CountAsync(revision => revision.NodeId == reset)));
        Assert.False(await ReadAsync(db => db.Nodes.AnyAsync(node => node.Title == "Guest")));

        await SaveAsync(admin, reset, [.. Enumerable.Range(1, 10).Select(number => $"{number}".PadLeft(25, 'x'))]);
        Assert.Equal(10, GetTags(await admin.GetStringAsync($"/pages/{reset}")).Count);
    }

    [Fact]
    public async Task Tag_that_no_page_has_disappears()
    {
        await SaveAsync(admin, reset, "VPN", "Office");
        await SaveAsync(admin, cables, "Office");

        await SaveAsync(admin, reset);

        Assert.Empty(GetTags(await admin.GetStringAsync($"/pages/{reset}")));
        Assert.Equal(["Office"], await ReadAsync(db => db.Tags.Select(tag => tag.Name).ToListAsync()));
        Assert.Empty(await SuggestAsync(admin, "vpn"));
    }

    [Fact]
    public async Task Deleted_page_is_not_in_the_list_or_the_suggestions()
    {
        await SaveAsync(admin, reset, "VPN");
        await SaveAsync(admin, cables, "VPN");
        var tag = GetAddress(await admin.GetStringAsync($"/pages/{reset}"));

        await admin.SubmitFormAsync($"/pages/delete/{cables}");
        Assert.Equal(["Reset"], GetTitles(await admin.GetStringAsync(tag)));

        await admin.SubmitFormAsync($"/pages/delete/{reset}");
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(tag)).StatusCode);
        Assert.Empty(await SuggestAsync(admin, "vpn"));
    }

    [Fact]
    public async Task Hidden_pages_are_not_listed_or_counted()
    {
        foreach (var page in new[] { reset, codes, bonus })
        {
            await SaveAsync(admin, page, "VPN");
        }

        var list = await cora.GetStringAsync(GetAddress(await cora.GetStringAsync($"/pages/{reset}")));

        Assert.Contains("1 page<", list);
        Assert.Equal(["Reset"], GetTitles(list));
        foreach (var name in new[] { "Codes", "Vault", "Bonus", "Payroll" })
        {
            Assert.DoesNotContain(name, list);
        }
    }

    [Fact]
    public async Task Tag_with_only_hidden_pages_does_not_exist_for_someone_else()
    {
        await SaveAsync(admin, codes, "Layoffs");
        await SaveAsync(admin, bonus, "Layoffs");
        var tag = GetAddress(await admin.GetStringAsync($"/pages/{codes}"));

        var hidden = await cora.GetAsync(tag);
        var missing = await cora.GetAsync("/tags/999999/layoffs");

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (hidden.StatusCode, missing.StatusCode));
        Assert.Equal(await missing.ReadWithoutTokenAsync(), await hidden.ReadWithoutTokenAsync());
        Assert.Equal(["Layoffs"], await SuggestAsync(admin, "lay"));
        Assert.Empty(await SuggestAsync(cora, "lay"));
        Assert.DoesNotContain("Codes", await cora.GetStringAsync("/search?q=layoffs"));

        // The name doesn't come back in another spelling either, because that would tell it is there.
        await SaveAsync(cora, reset, "layoffs");
        Assert.Equal(["layoffs"], GetTags(await cora.GetStringAsync($"/pages/{reset}")));

        // Now she sees one, so it keeps its name.
        await SaveAsync(cora, cables, "LAYOFFS");
        Assert.Equal(["layoffs"], GetTags(await cora.GetStringAsync($"/pages/{cables}")));
        Assert.Equal(1, await ReadAsync(db => db.Tags.CountAsync()));
    }

    [Fact]
    public async Task Suggestions_begin_with_the_text_first_and_then_by_how_many_pages()
    {
        await SaveAsync(admin, reset, "Old printer", "Printer", "Print room", "100% done", "a_b");
        await SaveAsync(admin, cables, "Print room", "Office");

        Assert.Equal(["Print room", "Printer", "Old printer"], await SuggestAsync(cora, "prin"));
        Assert.Equal(["Old printer"], await SuggestAsync(cora, "printer old"));
        Assert.Equal(["100% done"], await SuggestAsync(cora, "%"));
        Assert.Equal(["a_b"], await SuggestAsync(cora, "_"));
        Assert.Empty(await SuggestAsync(cora, " "));
        Assert.Empty(await SuggestAsync(cora, "\0"));

        await SaveAsync(admin, cables, [.. Enumerable.Range(1, 10).Select(number => $"Many {number}")]);
        Assert.Equal(8, (await SuggestAsync(cora, "many")).Count);
    }

    [Fact]
    public async Task Tags_are_shown_as_text()
    {
        await SaveAsync(admin, reset, "<img src=x>");

        foreach (var address in new[]
        {
            $"/pages/{reset}", $"/pages/edit/{reset}", GetAddress(await admin.GetStringAsync($"/pages/{reset}")), "/search?q=img",
        })
        {
            Assert.DoesNotContain("<img src=x>", await admin.GetStringAsync(address));
        }
    }

    [Fact]
    public async Task Draft_keeps_the_tags_and_makes_none()
    {
        await SaveAsync(admin, reset, "VPN");
        foreach (var address in new[] { $"/pages/edit/{reset}", $"/pages/new/{network}" })
        {
            await cora.SubmitFormAsync($"{address}?handler=Draft",
                ("Form.Title", "Draft"), ("RevisionNumber", "2"), ("TagNames", "Office"), ("TagNames", "Guest"));

            Assert.Equal(["Office", "Guest"], GetChosen(await cora.GetStringAsync(address)));
        }

        Assert.Equal(["VPN"], GetChosen(await admin.GetStringAsync($"/pages/edit/{reset}")));
        Assert.Equal(["VPN"], await ReadAsync(db => db.Tags.Select(tag => tag.Name).ToListAsync()));
        var refused = await cora.SubmitFormAsync(
            $"/pages/edit/{reset}?handler=Draft", ("Form.Title", "Draft"), ("TagNames", new string('a', 26)));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task Refused_save_keeps_what_was_chosen()
    {
        var response = await admin.SubmitFormAsync($"/pages/edit/{reset}", ("Form.Title", ""), ("RevisionNumber", "1"), ("TagNames", "VPN"));

        Assert.Equal(["VPN"], GetChosen(await response.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Old_version_comes_back_with_the_tags_of_today()
    {
        await SaveAsync(admin, reset, "VPN");
        await SaveAsync(admin, reset, "Office");

        await ReadAsync(async db =>
        {
            await using var scope = app.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<RestoreRevisionHandler>().HandleAsync(
                new RestoreRevisionCommand(reset, 2, 3, app.AdminId), CancellationToken.None);
        });

        Assert.Equal(4, await ReadAsync(db => db.PageRevisions.CountAsync(revision => revision.NodeId == reset)));
        Assert.Equal(["Office"], GetTags(await admin.GetStringAsync($"/pages/{reset}")));
    }

    [Fact]
    public async Task Copy_has_the_tags_and_a_template_does_not()
    {
        await SaveAsync(admin, reset, "VPN");

        await admin.SubmitFormAsync($"/sections/copy/{wifi}", ("Form.Name", "Wi-Fi 2"), ("Form.Title", "Wi-Fi 2"), ("Name", "Wi-Fi 2"));

        var copy = await ReadAsync(db => db.Nodes.Where(node => node.Title == "Reset").MaxAsync(node => node.Id));
        Assert.NotEqual(reset, copy);
        Assert.Equal(["VPN"], GetTags(await admin.GetStringAsync($"/pages/{copy}")));
        Assert.Equal(["Reset", "Reset"], GetTitles(await admin.GetStringAsync("/search?q=vpn")));

        await admin.SubmitFormAsync($"/templates/new/{reset}", ("Form.Name", "Guide"));
        var template = await ReadAsync(db => db.PageTemplates.Select(item => item.Id).SingleAsync());
        Assert.Empty(GetChosen(await admin.GetStringAsync($"/pages/new/{network}?template={template}")));
    }

    [Fact]
    public async Task Exports_have_the_tags_under_the_title()
    {
        await SaveAsync(admin, reset, "VPN", "R&D");

        Assert.Contains("<h1>Reset</h1>\n<p><small>Tags: R&amp;D, VPN</small></p>", await ExportAsync("html", ".html"));
        Assert.Contains("# Reset\n\nTags: R&D, VPN\n\nHi", (await ExportAsync("markdown", ".md")).Replace("\\", ""));
        var pdf = await admin.GetFromJsonAsync<JsonElement>($"/export?item={reset}&handler=Pdf");
        Assert.Equal(["R&D", "VPN"], pdf.GetProperty("items")[0].GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()));
        Assert.DoesNotContain("Tags:", await ExportAsync("html", ".html", cables));
    }

    [Fact]
    public async Task Search_finds_a_tag_after_a_title_and_before_the_text()
    {
        var often = string.Concat(Enumerable.Repeat("<p>router router router</p>", 50));
        await SaveAsync(admin, reset, "Router");
        await admin.SubmitFormAsync($"/pages/new/{network}", ("Form.Title", "Aaa"), ("Form.Html", often));
        await admin.SubmitFormAsync($"/pages/new/{network}", ("Form.Title", "Old router"));

        Assert.Equal(["Old router", "Reset", "Aaa"], GetTitles(await admin.GetStringAsync("/search?q=router")));
        Assert.Equal(["Reset"], GetTitles(await admin.GetStringAsync("/search?q=router+hi"))); // One word in each.
        Assert.Contains("<mark>Router</mark>", await admin.GetStringAsync("/search?q=router+hi"));

        // Also when no page has all the words, and with a mistake in it.
        Assert.Equal(["Old router", "Reset", "Aaa"], GetTitles(await admin.GetStringAsync("/search?q=router+zzz")));
        Assert.Equal(["Reset"], GetTitles(await admin.GetStringAsync("/search?q=routter+hi")));

        await SaveAsync(admin, reset);
        Assert.Equal(["Old router", "Aaa"], GetTitles(await admin.GetStringAsync("/search?q=router")));
    }

    [Fact]
    public async Task Page_with_too_many_words_can_have_tags()
    {
        var words = string.Join(' ', Enumerable.Range(1, 60_000).Select(number => $"w{number:x6}"));
        await admin.SubmitFormAsync($"/pages/edit/{reset}",
            ("Form.Title", "Reset"), ("Form.Html", $"<p>{words}</p>"), ("RevisionNumber", "1"), ("TagNames", "VPN"));

        Assert.Equal(["Reset"], GetTitles(await admin.GetStringAsync("/search?q=vpn")));
    }

    [Fact]
    public async Task Pages_with_the_same_new_tags_can_be_saved_at_once()
    {
        var pages = await Task.WhenAll(Enumerable.Range(1, 8).Select(async number =>
        {
            await using var scope = app.Services.CreateAsyncScope();
            string[] tags = number % 2 == 0 ? ["alpha", "beta", "gamma"] : ["Gamma", "Beta", "Alpha"];
            return await scope.ServiceProvider.GetRequiredService<CreatePageHandler>().HandleAsync(
                new CreatePageCommand(network, $"Page {number}", $"<p>brandnew{(char)('a' + number)}</p>", app.AdminId, TagNames: tags),
                CancellationToken.None);
        }));

        Assert.All(pages, page => Assert.Equal(CreatePageStatus.Created, page.Status));
        Assert.Equal(3, await ReadAsync(db => db.Tags.CountAsync()));
        Assert.Equal(24, await ReadAsync(db => db.PageTags.CountAsync()));
    }

    [Fact]
    public async Task Shows_50_at_a_time()
    {
        await ReadAsync(async db =>
        {
            var tag = new Tag { Name = "Many" };
            foreach (var number in Enumerable.Range(1, 51))
            {
                var page = new Node { SpaceId = network, Kind = NodeKind.Page, Title = $"Page {number:00}", Position = number };
                db.PageTags.Add(new PageTag { Node = page, Tag = tag });
            }

            return await db.SaveChangesAsync();
        });
        var id = await ReadAsync(db => db.Tags.Select(tag => tag.Id).SingleAsync());

        Assert.Equal(50, GetTitles(await cora.GetStringAsync($"/tags/{id}")).Count);
        var second = await cora.GetStringAsync($"/tags/{id}?p=2");
        Assert.Equal(["Page 51"], GetTitles(second));
        Assert.Contains("51 pages", second);
    }

    private async Task SaveAsync(HttpClient browser, long page, params string[] tags)
    {
        var response = await SubmitAsync(browser, page, tags);
        Assert.Contains("Page saved", await response.Content.ReadAsStringAsync());
    }

    private async Task<HttpResponseMessage> SubmitAsync(HttpClient browser, long page, string[] tags)
    {
        var newest = await ReadAsync(db => db.PageRevisions.Where(revision => revision.NodeId == page)
            .OrderByDescending(revision => revision.Number).Select(revision => new { revision.Number, revision.Title }).FirstAsync());
        return await browser.SubmitMultipartFormAsync($"/pages/edit/{page}",
        [
            ("Form.Title", newest.Title), ("Form.Html", "<p>Hi</p>"), ("RevisionNumber", $"{newest.Number}"),
            .. tags.Select(tag => ("TagNames", tag)),
        ]);
    }

    private static async Task<IReadOnlyList<string>> SuggestAsync(HttpClient browser, string text) =>
        (await browser.GetFromJsonAsync<List<string>>($"/tags/suggestions?q={Uri.EscapeDataString(text)}"))!;

    private async Task<string> ExportAsync(string format, string ending, long? page = null)
    {
        using var zip = new ZipArchive(await admin.GetStreamAsync($"/export?item={page ?? reset}&format={format}"));
        using var reader = new StreamReader(zip.Entries.Single(entry => entry.Name.EndsWith(ending, StringComparison.Ordinal)).Open());
        return await reader.ReadToEndAsync();
    }

    private static IReadOnlyList<string> GetTags(string html) =>
        [.. Regex.Matches(html, "<a class=\"tag\"[^>]*>([^<]*)<").Select(match => WebUtility.HtmlDecode(match.Groups[1].Value))];

    private static string GetAddress(string html) => Regex.Match(html, "<a class=\"tag\" href=\"([^\"]+)\"").Groups[1].Value;

    // On the form, without the empty one in the template.
    private static IReadOnlyList<string> GetChosen(string html) =>
        [.. Regex.Matches(html, "name=\"TagNames\" value=\"([^\"]+)\"").Select(match => WebUtility.HtmlDecode(match.Groups[1].Value))];

    private static IReadOnlyList<string> GetTitles(string html) =>
        [.. Regex.Matches(html.Replace("<mark>", "").Replace("</mark>", ""), "<span class=\"row-title\">([^<]*)<")
            .Select(match => match.Groups[1].Value.Trim())];

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
