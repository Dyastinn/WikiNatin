using System.Net;
using System.Text.Json;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace WikiNatin.GuideSite;

public static class People
{
    // Makes the wiki and writes the guide. The others are made up, and write the examples.
    public const string Admin = "WikiNatin team";
    public const string Editor = "WikiNatin team";
    public static readonly string[] Others = ["Ana Reyes", "Ben Cruz"];

    // Only reads. What this one sees is what the site shows, so the app itself leaves out the buttons to change things.
    public const string Reader = "Reader";
}

// Addresses are from "/pages/5" in the app to "it-support/printers/the-printer-does-not-print/" on the site.
public record Places(HttpClient Reader, IReadOnlyDictionary<string, string> Addresses);

// Fills an empty WikiNatin through its own forms, like a person does in a browser.
public class WikiFiller(Uri address)
{
    // Only for this wiki, which is thrown away afterwards.
    private readonly string password = Guid.NewGuid().ToString();
    private readonly Dictionary<string, HttpClient> browsers = [];
    private readonly Dictionary<string, string> addresses = [];
    private readonly List<string> sectionIds = [];

    private HttpClient Admin => browsers[People.Admin];

    public async Task<Places> FillAsync(IEnumerable<GuideSpace> spaces)
    {
        await SetUpPeopleAsync();
        foreach (var space in spaces)
        {
            await AddSpaceAsync(space);
        }

        // The app shows these sections open, so the sidebar has everything on every page.
        var reader = browsers[People.Reader];
        reader.DefaultRequestHeaders.Add("Cookie", $"open-sections={string.Join('.', sectionIds)}");
        return new Places(reader, addresses);
    }

    private async Task SetUpPeopleAsync()
    {
        browsers[People.Admin] = CreateBrowser();
        await SubmitAsync(Admin, "/setup",
            ("Form.Name", People.Admin), ("Form.Email", GetEmail(People.Admin)), ("Form.Password", password), ("Form.RepeatPassword", password));
        var writers = await AddRoleAsync("Writers", "Edit");
        var readers = await AddRoleAsync("Readers", "View");
        foreach (var name in People.Others)
        {
            await AddPersonAsync(name, writers);
        }

        await AddPersonAsync(People.Reader, readers);
    }

    private async Task<string> AddRoleAsync(string name, string level)
    {
        var role = await SubmitAsync(Admin, "/roles/new", ("Form.Name", name));
        await SubmitAsync(Admin, role.Path, ("AllSpaces", level));
        return role.Path.Split('/')[2];
    }

    private async Task AddPersonAsync(string name, string roleId)
    {
        var page = await SubmitAsync(Admin, "/users/new", ("Form.Name", name), ("Form.Email", GetEmail(name)), ("RoleIds", roleId));
        var temporary = page.Document.QuerySelector("dl.facts code")!.TextContent;
        var browser = browsers[name] = CreateBrowser();
        await SubmitAsync(browser, "/signin", ("Form.Email", GetEmail(name)), ("Form.Password", temporary));
        await SubmitAsync(browser, "/account",
            ("Form.CurrentPassword", temporary), ("Form.NewPassword", password), ("Form.RepeatPassword", password));
    }

    private async Task AddSpaceAsync(GuideSpace space)
    {
        var id = GetId(await SubmitAsync(Admin, "/spaces/new", ("Form.Name", space.Name), ("Form.Description", space.Description)));
        addresses.Add($"/spaces/{id}", $"{space.Slug}/");
        foreach (var section in space.Sections)
        {
            var place = $"{space.Slug}/";
            var inSection = "";
            if (section.Name is not null)
            {
                var sectionId = GetId(await SubmitAsync(Admin, $"/sections/new/{id}", ("Form.Name", section.Name)));
                place += $"{Slugs.From(section.Name)}/";
                inSection = $"section={sectionId}";
                addresses.Add($"/sections/{sectionId}", place);
                sectionIds.Add(sectionId);
            }

            foreach (var page in section.Pages)
            {
                await AddPageAsync(page, id, inSection, place);
            }
        }
    }

    private async Task AddPageAsync(GuidePage page, string spaceId, string inSection, string place)
    {
        var browser = browsers[page.Author];
        var form = $"/pages/new/{spaceId}?{inSection}";
        var upload = $"/files/add?space={spaceId}&{inSection}";

        var images = new Dictionary<string, string>();
        if (page.Folder is not null && Directory.Exists(Path.Combine(page.Folder, "images")))
        {
            foreach (var path in Directory.GetFiles(Path.Combine(page.Folder, "images")))
            {
                var name = $"images/{Path.GetFileName(path)}";
                if (page.Markdown.Contains($"({name})", StringComparison.Ordinal))
                {
                    images[name] = await UploadAsync(browser, form, upload, path);
                }
            }
        }

        var fields = new List<(string, string)> { ("Form.Title", page.Title), ("Form.Html", PageText.ToHtml(page.Markdown, images)) };
        fields.AddRange(page.Tags.Select(tag => ("TagNames", tag)));
        foreach (var path in page.Files)
        {
            fields.Add(("NewFileIds", (await UploadAsync(browser, form, upload, path)).Split('/')[^1]));
        }

        var saved = await SubmitAsync(browser, form, [.. fields]);
        var id = GetId(saved);
        addresses.Add($"/pages/{id}", $"{place}{Slugs.From(page.Title)}/");
        await AddCommentsAsync(page, id);
        if (page.IsPinned)
        {
            await SubmitAsync(Admin, $"/pages/{id}", ("IsPinned", "true"));
        }
    }

    private async Task AddCommentsAsync(GuidePage page, string id)
    {
        foreach (var comment in page.Comments)
        {
            var isReply = comment.StartsWith('>');
            var (name, text) = comment.TrimStart('>', ' ').Split(": ", 2) is [var first, var second] ? (first, second) : default;
            var open = await ReadAsync(await browsers[name].GetAsync($"/pages/{id}"));
            var form = (IHtmlFormElement)open.Document.QuerySelectorAll(isReply ? "details.reply form" : "form.comment-form").Last();
            await SendAsync(browsers[name], open, form, [("Form.Text", text)]);
        }
    }

    // Returns the address of the file in the app.
    private async Task<string> UploadAsync(HttpClient browser, string formAddress, string address, string path)
    {
        var form = await ReadAsync(await browser.GetAsync(formAddress));
        var token = form.Document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        using var content = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new ByteArrayContent(await File.ReadAllBytesAsync(path)), "Upload", Path.GetFileName(path) },
        };
        using var response = await browser.PostAsync(address, content);
        var answer = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Uploading {path} was refused: {answer}");
        }

        var url = JsonDocument.Parse(answer).RootElement.GetProperty("url").GetString()!;
        addresses.TryAdd(url, $"files/{url.Split('/')[^1]}-{Path.GetFileName(path)}");
        return url;
    }

    // Opens the page, fills in the form that has these fields, and sends it.
    private static async Task<OpenPage> SubmitAsync(HttpClient browser, string address, params (string Name, string Value)[] fields)
    {
        var page = await ReadAsync(await browser.GetAsync(address));
        var form = page.Document.Forms.FirstOrDefault(form => form.Elements.Any(field => field.GetAttribute("name") == fields[0].Name))
            ?? throw new InvalidOperationException($"{address} has no form with {fields[0].Name}.");
        return await SendAsync(browser, page, form, fields);
    }

    private static async Task<OpenPage> SendAsync(HttpClient browser, OpenPage page, IHtmlFormElement form, (string Name, string Value)[] fields)
    {
        // What is in the form already, such as the token against forged forms.
        var given = fields.Select(field => field.Name).ToHashSet();
        var values = form.QuerySelectorAll("input[name]").OfType<IHtmlInputElement>()
            .Where(input => !given.Contains(input.Name!) && (input.Type is not ("checkbox" or "radio" or "file") || input.IsChecked))
            .Select(input => (input.Name!, input.Value))
            .Concat(fields)
            .Select(field => KeyValuePair.Create(field.Item1, field.Item2));
        var target = new Uri(new Uri(browser.BaseAddress!, page.Path), form.GetAttribute("action") ?? page.Address);
        var answer = await ReadAsync(await browser.PostAsync(target, new FormUrlEncodedContent(values)));
        var problem = answer.Document.QuerySelector(".field-error:not(:empty), .alert-error");
        return problem is null
            ? answer
            : throw new InvalidOperationException($"{page.Path} refused the form: {problem.TextContent.Trim()}");
    }

    private static async Task<OpenPage> ReadAsync(HttpResponseMessage response)
    {
        var address = response.RequestMessage!.RequestUri!;
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"{address} answered {(int)response.StatusCode}.");
        }

        return new OpenPage(address.AbsolutePath, address.PathAndQuery, new HtmlParser().ParseDocument(await response.Content.ReadAsStringAsync()));
    }

    // From "/pages/5/the-title", where the app goes after saving.
    private static string GetId(OpenPage page) => page.Path.Split('/')[2];

    private static string GetEmail(string name) => $"{Slugs.From(name)}@example.com";

    private HttpClient CreateBrowser() => new(new SocketsHttpHandler { CookieContainer = new CookieContainer() }) { BaseAddress = address };

    private record OpenPage(string Path, string Address, IHtmlDocument Document);
}
