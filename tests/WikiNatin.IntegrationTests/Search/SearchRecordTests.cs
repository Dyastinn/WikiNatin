using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests.Search;

public class SearchRecordTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private TestApp app = null!;
    private HttpClient admin = null!;
    private long space;
    private long router;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        space = await app.CreateSpaceAsync("Network");
        router = await app.CreatePageAsync(space, "Router");
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Searches_are_listed_by_what_came_of_them()
    {
        await admin.GetStringAsync("/search?q=Sirang%20%20Bubong%20");
        await admin.GetStringAsync("/search?q=sirang%20bubong");
        await admin.GetStringAsync("/search?q=router");
        await OpenFirstAsync(admin, "rout");

        Assert.Equal(["sirang bubong"], await ListAsync("nothing"));
        Assert.Equal(["router"], await ListAsync("notopened"));
        Assert.Equal(["rout"], await ListAsync("opened"));
        Assert.Equal(["sirang bubong", "rout", "router"], await ListAsync("something-else")); // All, the most searched first.
        Assert.Matches("(?s)sirang bubong</span></td>\\s*<td>2</td>", await admin.GetStringAsync("/settings/searches"));
        Assert.Contains($"href=\"/pages/{router}/router\">Router</a>", await admin.GetStringAsync("/settings/searches?show=opened"));
    }

    [Fact]
    public async Task Opening_a_result_leads_to_the_normal_address()
    {
        var opened = await OpenFirstAsync(admin, "router");

        Assert.Equal($"/pages/{router}/router", opened.RequestMessage!.RequestUri!.PathAndQuery);
        Assert.Equal(router, (await ReadAsync(db => db.SearchRecords.SingleAsync())).OpenedPageId);
    }

    [Fact]
    public async Task Words_that_led_to_a_page_once_are_not_listed_as_not_opened()
    {
        await OpenFirstAsync(admin, "router");
        await admin.GetStringAsync("/search?q=router"); // Back to the results.

        Assert.Empty(await ListAsync("notopened"));
        Assert.Equal(["router"], await ListAsync("opened"));
    }

    // The closest pages may not be what someone needs, so it counts as a missing page.
    [Fact]
    public async Task Search_that_only_shows_the_closest_pages_found_nothing()
    {
        await admin.GetAsync("/search?q=router%20zzz");

        Assert.Equal(0, (await ReadAsync(db => db.SearchRecords.SingleAsync())).FoundCount);
    }

    [Fact]
    public async Task Next_page_of_the_results_is_the_same_search()
    {
        for (var number = 1; number <= 21; number++)
        {
            await app.CreatePageAsync(space, $"Printer {number}");
        }

        var first = WebUtility.HtmlDecode(await admin.GetStringAsync("/search?q=printer"));
        var next = Regex.Match(first, "href=\"(\\?p=2[^\"]*)\"").Groups[1].Value;
        var second = WebUtility.HtmlDecode(await admin.GetStringAsync("/search" + next));
        await admin.GetAsync(Regex.Match(second, "href=\"(/pages/[^\"]*search=[^\"]*)\"").Groups[1].Value);

        var record = await ReadAsync(db => db.SearchRecords.SingleAsync());
        Assert.Equal(21, record.FoundCount);
        Assert.NotNull(record.OpenedPageId);
    }

    [Fact]
    public async Task Nothing_says_who_searched()
    {
        await admin.GetStringAsync("/search?q=router");

        var columns = await ReadAsync(db => db.Database
            .SqlQuery<string>($"SELECT column_name::text AS \"Value\" FROM information_schema.columns WHERE table_name = 'search_records'")
            .ToListAsync());

        Assert.Equal(["found_count", "id", "opened_page_id", "searched_on", "words"], columns.Order());
        Assert.Contains("without your name", await admin.GetStringAsync("/search?q=router"));
    }

    [Fact]
    public async Task Searches_are_kept_for_a_year()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await ReadAsync(async db =>
        {
            db.SearchRecords.AddRange(
                new SearchRecord { Id = Guid.NewGuid(), Words = "almost a year", FoundCount = 0, SearchedOn = today.AddYears(-1).AddDays(1) },
                new SearchRecord { Id = Guid.NewGuid(), Words = "too old", FoundCount = 0, SearchedOn = today.AddYears(-1).AddDays(-1) });
            return await db.SaveChangesAsync();
        });

        await admin.GetStringAsync("/search?q=new");

        Assert.Equal(["almost a year", "new"], (await ListAsync("nothing")).Order());
    }

    [Fact]
    public async Task Hidden_page_and_wrong_or_old_ids_record_nothing()
    {
        var old = Guid.NewGuid();
        await ReadAsync(async db =>
        {
            db.SearchRecords.Add(new SearchRecord
            {
                Id = old,
                Words = "router",
                FoundCount = 1,
                SearchedOn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3),
            });
            return await db.SaveChangesAsync();
        });
        var cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        await cora.GetStringAsync("/search?q=router");
        var own = await ReadAsync(db => db.SearchRecords.SingleAsync(record => record.Id != old));

        Assert.Equal(0, own.FoundCount);
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/pages/{router}?search={own.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/pages/{router}?search={old}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/pages/{router}?search={Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/pages/{router}?search=x")).StatusCode);
        Assert.Equal(0, await ReadAsync(db => db.SearchRecords.CountAsync(record => record.OpenedPageId != null)));
    }

    [Fact]
    public async Task Deleted_page_is_not_named()
    {
        await OpenFirstAsync(admin, "rout");
        await admin.SubmitFormAsync($"/pages/delete/{router}");

        Assert.Equal(["rout"], await ListAsync("opened"));
        Assert.DoesNotContain(">Router</a>", await admin.GetStringAsync("/settings/searches?show=opened"));
    }

    [Fact]
    public async Task Admin_can_delete_a_search()
    {
        await admin.GetStringAsync("/search?q=my%20secret");
        await admin.GetStringAsync("/search?q=other");

        var deleted = await DeleteAsync(admin, "my secret");

        Assert.Contains("The search was deleted.", await deleted.Content.ReadAsStringAsync());
        Assert.Equal(["other"], await ListAsync("nothing"));
        Assert.Equal(HttpStatusCode.NotFound, (await DeleteAsync(admin, "")).StatusCode);
    }

    [Fact]
    public async Task Only_an_admin_sees_and_deletes_searches()
    {
        await admin.GetStringAsync("/search?q=secret");
        var cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora", allSpaces: AccessLevel.Manage));

        var signedOut = app.CreateSignedOutClient();

        foreach (var address in new[] { "/settings/searches", "/settings/searches?handler=Export" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync(address)).StatusCode);
            var answer = await signedOut.GetAsync(address);
            Assert.NotEqual("text/csv", answer.Content.Headers.ContentType?.MediaType);
            Assert.DoesNotContain("secret", await answer.Content.ReadAsStringAsync());
        }

        Assert.DoesNotContain("/settings/searches", await cora.GetStringAsync("/"));
        Assert.Equal(HttpStatusCode.Forbidden, (await DeleteAsync(cora, "secret")).StatusCode);
        Assert.Equal(1, await ReadAsync(db => db.SearchRecords.CountAsync()));
    }

    [Fact]
    public async Task Export_has_all_searches_and_no_formulas()
    {
        await OpenFirstAsync(admin, "router");
        await admin.GetStringAsync($"/search?q={Uri.EscapeDataString("=1+1 \"niño\", ok")}");

        var export = await admin.GetAsync("/settings/searches?handler=Export");

        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"searches-{today}.csv", export.Content.Headers.ContentDisposition?.FileName);
        var lines = System.Text.Encoding.UTF8.GetString(await export.Content.ReadAsByteArrayAsync()).TrimStart('\uFEFF').Split("\r\n");
        Assert.Equal("\"Words\",\"Times\",\"Last searched\",\"Result\",\"Page\"", lines[0]);
        Assert.Contains($"\"router\",\"1\",\"{today}\",\"Page opened\",\"Router\"", lines);
        Assert.Contains($"\"'=1+1 \"\"niño\"\", ok\",\"1\",\"{today}\",\"Found nothing\",\"\"", lines);
        Assert.Contains("/settings/searches?handler=Export", await admin.GetStringAsync("/settings/searches"));
    }

    [Fact]
    public async Task Export_has_more_rows_than_the_table_can_show()
    {
        await ReadAsync(async db =>
        {
            db.SearchRecords.AddRange(Enumerable.Range(1, 1001).Select(number => new SearchRecord
            {
                Id = Guid.NewGuid(),
                Words = $"word {number}",
                FoundCount = 0,
                SearchedOn = DateOnly.FromDateTime(DateTime.UtcNow),
            }));
            return await db.SaveChangesAsync();
        });

        Assert.Equal(1001, Regex.Count(await admin.GetStringAsync("/settings/searches?handler=Export"), "\"word "));
    }

    [Fact]
    public async Task Table_has_pages_and_can_be_searched_and_both_keep_the_choice()
    {
        await ReadAsync(async db =>
        {
            db.SearchRecords.AddRange(Enumerable.Range(1, 30).Select(number => new SearchRecord
            {
                Id = Guid.NewGuid(),
                Words = $"printer {number:00}",
                FoundCount = 0,
                SearchedOn = DateOnly.FromDateTime(DateTime.UtcNow),
            }));
            return await db.SaveChangesAsync();
        });

        var first = WebUtility.HtmlDecode(await admin.GetStringAsync("/settings/searches?show=nothing&size=10"));

        Assert.Equal(10, Regex.Count(first, "class=\"table-name\""));
        Assert.Contains("href=\"?p=3&size=10&show=nothing\"", first);
        Assert.Contains("name=\"show\" value=\"nothing\"", first);
        Assert.Equal(["printer 21"], (await ListAsync("nothing&size=10&p=3")).Take(1));
        Assert.Equal(["printer 07"], await ListAsync("nothing&q=07"));
        Assert.Empty(await ListAsync("opened&q=07"));
    }

    [Fact]
    public async Task Words_are_shown_as_text()
    {
        await admin.GetStringAsync($"/search?q={Uri.EscapeDataString("<script>alert(1)</script>")}");

        var html = await admin.GetStringAsync("/settings/searches");

        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.DoesNotContain("<script>alert", html);
    }

    private static async Task<HttpResponseMessage> OpenFirstAsync(HttpClient browser, string words)
    {
        var html = WebUtility.HtmlDecode(await browser.GetStringAsync($"/search?q={words}"));
        return await browser.GetAsync(Regex.Match(html, "href=\"(/pages/[^\"]*search=[^\"]*)\"").Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> DeleteAsync(HttpClient browser, string words) =>
        await browser.PostAsync("/settings/searches", new FormUrlEncodedContent(
            await browser.AddTokenAsync("/account", [("Words", words)])));

    private async Task<List<string>> ListAsync(string show) =>
        [.. Regex.Matches(await admin.GetStringAsync($"/settings/searches?show={show}"), "class=\"table-name\">([^<]*)<")
            .Select(match => match.Groups[1].Value)];

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
