using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Files;

// Files on a page. Tests allow 2 MB (TestApp).
public class AttachTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7 hello");

    private TestApp app = null!;
    private HttpClient admin = null!;
    private HttpClient cora = null!;
    private long role;
    private long space;
    private long wifi;
    private long reset;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        admin = app.CreateClient();
        cora = app.CreateSignedOutClient();
        cora.DefaultRequestHeaders.Add("Cookie", await app.CreateUserAsync("Cora"));
        space = await app.CreateSpaceAsync("Network");
        wifi = await app.CreateSectionAsync(space, "Wi-Fi");
        reset = await app.CreatePageAsync(space, "Reset", wifi);
        role = await ReadAsync(async db =>
        {
            var added = new Role { Name = "IT" };
            db.Roles.Add(added);
            await db.SaveChangesAsync();
            var user = await db.Users.SingleAsync(user => user.Name == "Cora");
            db.UserRoles.Add(new IdentityUserRole<long> { UserId = user.Id, RoleId = added.Id });
            await db.SaveChangesAsync();
            return added.Id;
        });
    }

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Attached_file_downloads_exactly_the_same()
    {
        var response = await AttachAsync(admin, "Año 2026 – plan.pdf", Pdf);

        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Page saved", html);
        Assert.Contains("Año 2026 – plan.pdf", html);
        var file = await admin.GetAsync($"/files/{await GetFileIdAsync()}");
        Assert.Equal(Pdf, await file.Content.ReadAsByteArrayAsync());
        Assert.Equal("application/pdf", file.Content.Headers.ContentType!.MediaType);
        Assert.Equal(("attachment", "Año 2026 – plan.pdf"),
            (file.Content.Headers.ContentDisposition!.DispositionType, file.Content.Headers.ContentDisposition.FileNameStar));
        Assert.Equal("nosniff", Assert.Single(file.Headers.GetValues("X-Content-Type-Options")));
        Assert.Contains("sandbox", Assert.Single(file.Headers.GetValues("Content-Security-Policy")));
        Assert.True(file.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task Wrong_files_are_refused_and_nothing_is_kept()
    {
        var program = "MZ\0\0program"u8.ToArray();
        foreach (var (name, content, message) in new[]
        {
            ("empty.pdf", [], "This file is empty."),
            ("big.txt", Enumerable.Repeat((byte)'a', 2 * 1024 * 1024 + 1).ToArray(), "bigger than 2 MB"),
            ("page.html", "<script>alert(1)</script>"u8.ToArray(), "This kind of file isn’t allowed."),
            ("image.svg", "<svg/>"u8.ToArray(), "This kind of file isn’t allowed."),
            ("plan.pdf.exe", program, "This kind of file isn’t allowed."),
            ("plan", Pdf, "This kind of file isn’t allowed."),
            (".pdf", Pdf, "This kind of file isn’t allowed."),
            ("plan.pdf", program, "isn’t what its name says"),
            ("notes.txt", program, "isn’t what its name says"),
            ("sheet.xlsx", Pdf, "isn’t what its name says"),
            ("photo.png", Pdf, "isn’t what its name says"),
            ("photo.jpg", TestFiles.CreateImage(SKEncodedImageFormat.Png), "isn’t what its name says"),
            ("half.png", TestFiles.CreateImage(SKEncodedImageFormat.Png)[..60], "isn’t what its name says"),
        })
        {
            var response = await AttachAsync(admin, name, content);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(message, await ReadErrorAsync(response));
        }

        Assert.Equal(0, await ReadAsync(db => db.Files.CountAsync()));
        Assert.Empty(GetFilesOnDisk());
    }

    [Fact]
    public async Task Someone_can_have_one_gigabyte_that_is_on_no_page()
    {
        var file = await UploadAsync(admin, $"item={reset}", "big.pdf");
        await ReadAsync(db => db.Files.ExecuteUpdateAsync(set => set.SetProperty(item => item.Size, 1024L * 1024 * 1024)));

        var refused = await admin.UploadAsync($"/files/add?item={reset}", "more.pdf", Pdf);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("Save your page first", await ReadErrorAsync(refused));
        Assert.Single(GetFilesOnDisk());

        await ReadAsync(async db =>
        {
            db.PageFiles.Add(new PageFile { NodeId = reset, FileId = file, AddedAt = DateTimeOffset.UtcNow, AddedById = app.AdminId });
            return await db.SaveChangesAsync();
        });
        await UploadAsync(admin, $"item={reset}", "more.pdf");
    }

    [Fact]
    public async Task Far_too_big_request_is_cut_off()
    {
        var response = await AttachAsync(admin, "big.txt", new byte[4 * 1024 * 1024]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(GetFilesOnDisk());
    }

    [Fact]
    public async Task Names_can_not_reach_other_folders_or_run_as_html()
    {
        await AttachAsync(admin, "../../../x.pdf", Pdf);
        await AttachAsync(admin, "..\\..\\y<script>alert(1)<x>.pdf", Pdf);

        Assert.Equal(["x.pdf", "yscriptalert(1)x.pdf"],
            await ReadAsync(db => db.Files.OrderBy(file => file.Id).Select(file => file.Name).ToListAsync()));
        Assert.DoesNotContain("<script>alert", await admin.GetStringAsync($"/pages/{reset}"));
        Assert.Equal(2, GetFilesOnDisk().Length);
        Assert.All(GetFilesOnDisk(), path => Assert.Matches("^[0-9a-f]{32}$", Path.GetFileName(path)));
        foreach (var path in GetFilesOnDisk())
        {
            // Nobody can run it, and only the app can read it.
            Assert.True(OperatingSystem.IsWindows() || File.GetUnixFileMode(path) == (UnixFileMode.UserRead | UnixFileMode.UserWrite));
        }
    }

    [Fact]
    public async Task Photo_is_kept_without_hidden_details()
    {
        // Details of a photo are in a part that starts with FF E1, right after the first two bytes.
        var photo = TestFiles.CreateImage(SKEncodedImageFormat.Jpeg);
        var details = "Exif\0\0Taken at Home Street 1"u8.ToArray();
        byte[] content = [.. photo[..2], 0xFF, 0xE1, 0, (byte)(details.Length + 2), .. details, .. photo[2..], .. "<?php hidden"u8];

        await AttachAsync(admin, "photo.jpg", content);

        var saved = await admin.GetByteArrayAsync($"/files/{await GetFileIdAsync()}");
        Assert.DoesNotContain("Home Street", Encoding.Latin1.GetString(saved));
        Assert.DoesNotContain("hidden", Encoding.Latin1.GetString(saved));
        using var image = SKBitmap.Decode(saved);
        Assert.Equal((8, 4), (image.Width, image.Height));
    }

    [Fact]
    public async Task Only_who_can_edit_attaches_and_deletes_and_who_can_view_downloads()
    {
        await AttachAsync(admin, "plan.pdf", Pdf);
        var id = await GetFileIdAsync();

        // Hidden: the same answer as for a file that doesn't exist.
        foreach (var address in new[] { $"/files/{id}", "/files/999", $"/pages/edit/{reset}" })
        {
            Assert.Equal((address, HttpStatusCode.NotFound), (address, (await cora.GetAsync(address)).StatusCode));
        }

        Assert.Equal(HttpStatusCode.NotFound, (await AttachAsync(cora, "mine.pdf", Pdf)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cora.RemoveFileAsync(reset, id)).StatusCode);

        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        Assert.Equal(Pdf, await cora.GetByteArrayAsync($"/files/{id}"));
        Assert.Equal(HttpStatusCode.Forbidden, (await cora.RemoveFileAsync(reset, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AttachAsync(cora, "mine.pdf", Pdf)).StatusCode);
        Assert.Single(GetFilesOnDisk());

        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);
        Assert.Equal(HttpStatusCode.OK, (await AttachAsync(cora, "mine.pdf", Pdf)).StatusCode);
        var form = await cora.GetStringAsync($"/pages/edit/{reset}");
        Assert.Contains($"form=\"page-form\" name=\"RemovedFileIds\" value=\"{id}\"", form); // Beside the form, but sent with it.
        Assert.Contains("id=\"page-form\"", form);
        Assert.Contains("data-attach ", form);
        Assert.Contains("data-attach ", await cora.GetStringAsync($"/pages/new/{space}"));
        Assert.DoesNotContain("data-attach ", await cora.GetStringAsync($"/pages/{reset}"));
        var html = await (await cora.RemoveFileAsync(reset, id)).Content.ReadAsStringAsync();
        Assert.DoesNotContain("plan.pdf", html);
        Assert.Contains("mine.pdf</a>", html);
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/files/{id}")).StatusCode);

        // Limited: closed again on the next request.
        await ReadAsync(db => db.Nodes.Where(node => node.Id == reset).ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, true)));
        var mine = await ReadAsync(db => db.Files.Where(file => file.Name == "mine.pdf").Select(file => file.Id).SingleAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/files/{mine}")).StatusCode);
    }

    [Fact]
    public async Task Copy_of_a_page_keeps_the_files_also_after_the_original_is_deleted()
    {
        await AttachAsync(admin, "plan.pdf", Pdf);
        await AttachAsync(admin, "old.pdf", Pdf);
        var ids = await ReadAsync(db => db.Files.OrderBy(file => file.Id).Select(file => file.Id).ToListAsync());
        await admin.RemoveFileAsync(reset, ids[1]);
        var other = await app.CreateSpaceAsync("Office");
        await app.GiveAsync(role, AccessPlace.ForSpace(other), AccessLevel.View);

        await admin.SubmitFormAsync($"/sections/copy/{wifi}?space={other}", ("Form.Name", "Wi-Fi"));
        var copy = await ReadAsync(db => db.Nodes.Where(node => node.SpaceId == other && node.Title == "Reset").Select(node => node.Id).SingleAsync());

        // Cora can open the copy, but not the original. The file is on disk once.
        var html = await cora.GetStringAsync($"/pages/{copy}");
        Assert.Contains("plan.pdf", html);
        Assert.DoesNotContain("old.pdf", html);
        Assert.Equal(Pdf, await cora.GetByteArrayAsync($"/files/{ids[0]}"));
        Assert.Equal(2, GetFilesOnDisk().Length);

        await admin.SubmitFormAsync($"/pages/delete/{reset}");
        Assert.Equal(Pdf, await cora.GetByteArrayAsync($"/files/{ids[0]}"));
        await admin.SubmitFormAsync($"/pages/delete/{copy}");
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/files/{ids[0]}")).StatusCode);
    }

    [Fact]
    public async Task Sections_have_no_files_and_a_page_has_a_limited_number()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await AttachAsync(admin, "plan.pdf", Pdf, wifi)).StatusCode);

        await ReadAsync(async db =>
        {
            db.PageFiles.AddRange(Enumerable.Range(1, 100).Select(_ => new PageFile
            {
                NodeId = reset,
                AddedAt = DateTimeOffset.UtcNow,
                AddedById = app.AdminId,
                File = new StoredFile
                {
                    Name = "x.pdf",
                    StorageKey = Guid.NewGuid().ToString("N"),
                    ContentType = "application/pdf",
                    Size = 1,
                    CreatedAt = DateTimeOffset.UtcNow,
                    CreatedById = app.AdminId,
                },
            }));
            return await db.SaveChangesAsync();
        });

        Assert.Contains("up to 100 attachments", await ReadTextAsync(await AttachAsync(admin, "plan.pdf", Pdf)));

        // In the database but not on disk.
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/files/{await ReadAsync(db => db.Files.MinAsync(file => file.Id))}")).StatusCode);
    }

    [Fact]
    public async Task New_page_is_saved_with_its_attachments()
    {
        var file = await UploadAsync(admin, $"space={space}", "form.pdf");

        var saved = await admin.SubmitFormAsync($"/pages/new/{space}", ("Form.Title", "Forms"), ("NewFileIds", $"{file}"));

        Assert.Contains("form.pdf</a>", await saved.Content.ReadAsStringAsync());
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.View);
        Assert.Equal(Pdf, await cora.GetByteArrayAsync($"/files/{file}"));
    }

    [Fact]
    public async Task Only_own_new_files_can_be_attached()
    {
        var secret = await app.CreatePageAsync(await app.CreateSpaceAsync("Payroll"), "Salaries");
        await AttachAsync(admin, "salaries.pdf", Pdf, secret);
        var saved = await GetFileIdAsync();
        var unsaved = await UploadAsync(admin, $"item={secret}", "bonus.pdf");
        await app.GiveAsync(role, AccessPlace.ForSpace(space), AccessLevel.Edit);

        foreach (var file in new[] { saved, unsaved, 999 })
        {
            // Not with a page, and not with a draft.
            var html = await (await cora.SubmitFormAsync(
                $"/pages/new/{space}", ("Form.Title", "Mine"), ("NewFileIds", $"{file}"))).Content.ReadAsStringAsync();
            Assert.Contains("Page created", html);
            Assert.DoesNotContain(".pdf", html);
            await SaveDraftAsync(cora, $"/pages/new/{space}", file);
            Assert.DoesNotContain(".pdf", await cora.GetStringAsync($"/pages/new/{space}"));
            Assert.Equal(HttpStatusCode.NotFound, (await cora.GetAsync($"/files/{file}")).StatusCode);
        }
    }

    [Fact]
    public async Task Draft_keeps_new_attachments()
    {
        foreach (var (address, place) in new[] { ($"/pages/new/{space}", $"space={space}"), ($"/pages/edit/{reset}", $"item={reset}") })
        {
            var file = await UploadAsync(admin, place, "form.pdf");
            await SaveDraftAsync(admin, address, file);
            Assert.Matches($"name=\"NewFileIds\" value=\"{file}\"", await admin.GetStringAsync(address));

            // Taken off again.
            await SaveDraftAsync(admin, address);
            Assert.DoesNotContain("form.pdf", await admin.GetStringAsync(address));
        }
    }

    [Fact]
    public async Task Refused_save_removes_nothing_and_attaches_nothing()
    {
        await AttachAsync(admin, "plan.pdf", Pdf);
        var id = await GetFileIdAsync();
        var file = await UploadAsync(admin, $"item={reset}", "new.pdf");

        // Someone else saved in the meantime: the newest revision is 2.
        var refused = await admin.SubmitFormAsync($"/pages/edit/{reset}",
            ("Form.Title", "Reset"), ("RevisionNumber", "1"), ("NewFileIds", $"{file}"), ("RemovedFileIds", $"{id}"));

        var form = await refused.Content.ReadAsStringAsync();
        Assert.Contains("Someone else saved this page", form);
        Assert.Matches($"value=\"{id}\"[^>]* checked", form);
        Assert.Contains($"name=\"NewFileIds\" value=\"{file}\"", form);
        Assert.Equal([id], await ReadAsync(db => db.PageFiles.Select(file => file.FileId).ToListAsync()));
    }

    [Fact]
    public async Task Limits_an_Admin_sets_count_from_the_next_upload()
    {
        await AttachAsync(admin, "plan.pdf", Pdf);
        var response = await SaveLimitsAsync("1", "2", " TXT, .log svg ");
        Assert.Contains("Settings saved", await response.Content.ReadAsStringAsync());

        foreach (var address in new[] { $"/pages/edit/{reset}", $"/pages/new/{space}" })
        {
            var form = await ReadTextAsync(await admin.GetAsync(address));
            Assert.Contains("data-max-bytes=\"1048576\"", form);
            Assert.Contains("data-too-big=\"This file is bigger than 1 MB.\"", form);
        }

        Assert.Contains("isn’t allowed", await ReadErrorAsync(await AttachAsync(admin, "new.pdf", Pdf)));
        Assert.Contains("bigger than 1 MB", await ReadErrorAsync(await AttachAsync(admin, "big.txt", [.. Enumerable.Repeat((byte)'a', 1024 * 1024 + 1)])));
        Assert.Contains("Page saved", await ReadTextAsync(await AttachAsync(admin, "image.svg", "<svg/>"u8.ToArray())));
        Assert.Contains("up to 2 attachments", await ReadTextAsync(await AttachAsync(admin, "notes.txt", "Hi"u8.ToArray())));

        // What was there stays. An svg can hold scripts, so it is sent as an unknown type.
        Assert.Equal(Pdf, await admin.GetByteArrayAsync($"/files/{await ReadAsync(db => db.Files.MinAsync(file => file.Id))}"));
        var svg = await admin.GetAsync($"/files/{await ReadAsync(db => db.Files.Where(file => file.Name == "image.svg").Select(file => file.Id).SingleAsync())}");
        Assert.Equal("application/octet-stream", svg.Content.Headers.ContentType!.MediaType);
    }

    [Theory]
    [InlineData("3", "10", "pdf", "Enter a number from 1 to 2.")]
    [InlineData("0", "10", "pdf", "Enter a number from 1 to 2.")]
    [InlineData("99999999999", "10", "pdf", "This value isn’t valid.")]
    [InlineData("a lot", "10", "pdf", "This value isn’t valid.")]
    [InlineData("", "10", "pdf", "Enter a number.")]
    [InlineData("1", "0", "pdf", "Enter a number from 1 to 1000.")]
    [InlineData("1", "1001", "pdf", "Enter a number from 1 to 1000.")]
    [InlineData("1", "10", " ", "Enter at least one file type.")]
    [InlineData("1", "10", ", .", "Use endings such as")]
    [InlineData("1", "10", "pdf ../x", "Use endings such as")]
    [InlineData("1", "10", "pdf\0", "a character that")]
    public async Task Wrong_limits_are_refused(string megabytes, string files, string types, string message)
    {
        Assert.Contains(message, await ReadTextAsync(await SaveLimitsAsync(megabytes, files, types)));

        var saved = await ReadAsync(db => db.FileLimits.SingleAsync());
        Assert.Equal((20, 100), (saved.MaxMegabytes, saved.MaxFiles));
        Assert.StartsWith("png ", saved.Types);
    }

    [Fact]
    public async Task Too_long_list_of_types_is_refused() =>
        Assert.Contains("too long", await ReadTextAsync(await SaveLimitsAsync("1", "10", new string('a', 501))));

    [Fact]
    public async Task Server_decides_when_an_Admin_allowed_more()
    {
        // 20 MB is saved, but this server allows 2.
        var html = await ReadTextAsync(await admin.GetAsync("/settings/files"));

        Assert.Contains("value=\"2\"", html);
        Assert.Contains("This server allows up to 2 MB.", html);
        Assert.DoesNotContain("can’t be saved now", html);
    }

    [Fact]
    public async Task Settings_say_when_files_can_not_be_saved()
    {
        // A file where the folder should be.
        await File.WriteAllTextAsync(app.FilesFolder, "");
        try
        {
            Assert.Contains("can’t be saved now", await ReadTextAsync(await admin.GetAsync("/settings/files")));
        }
        finally
        {
            File.Delete(app.FilesFolder);
        }
    }

    [Fact]
    public async Task Only_an_Admin_changes_the_limits()
    {
        // Also not who can manage users.
        await ReadAsync(db => db.Roles.Where(item => item.Id == role).ExecuteUpdateAsync(set => set.SetProperty(item => item.CanManageUsers, true)));
        var users = await cora.GetStringAsync("/users");
        Assert.Contains("/roles", users);
        Assert.DoesNotContain("/settings/files", users);
        Assert.Contains("/settings/files", await admin.GetStringAsync("/users"));

        Assert.Equal(HttpStatusCode.Forbidden, (await cora.GetAsync("/settings/files")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(
            cora, "/settings/files", ("Form.MaxMegabytes", "1"), ("Form.MaxFiles", "1"), ("Form.Types", "exe"))).StatusCode);
        Assert.Equal(100, await ReadAsync(db => db.FileLimits.Select(limits => limits.MaxFiles).SingleAsync()));
    }

    private Task<HttpResponseMessage> SaveLimitsAsync(string megabytes, string files, string types) => admin.SubmitMultipartFormAsync(
        "/settings/files", ("Form.MaxMegabytes", megabytes), ("Form.MaxFiles", files), ("Form.Types", types));

    private static async Task<string> ReadTextAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    // What the editor shows.
    private static async Task<string> ReadErrorAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("error").GetString()!;

    private string[] GetFilesOnDisk() =>
        Directory.Exists(app.FilesFolder) ? Directory.GetFiles(app.FilesFolder, "*", SearchOption.AllDirectories) : [];

    private static async Task<long> UploadAsync(HttpClient browser, string place, string name)
    {
        var response = await browser.UploadAsync($"/files/add?{place}", name, Pdf);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetInt64();
    }

    private static async Task SaveDraftAsync(HttpClient browser, string address, params long[] files) =>
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync(browser, address + "?handler=Draft",
            [("Form.Title", "x"), ("RevisionNumber", "1"), .. files.Select(file => ("NewFileIds", $"{file}"))])).StatusCode);

    private Task<HttpResponseMessage> AttachAsync(HttpClient browser, string name, byte[] content, long? page = null) =>
        browser.AttachAsync(page ?? reset, name, content);

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient browser, string address, params (string Name, string Value)[] fields) =>
        await browser.PostAsync(address, new FormUrlEncodedContent(await browser.AddTokenAsync("/account", fields)));

    private Task<long> GetFileIdAsync() => ReadAsync(db => db.Files.Select(file => file.Id).SingleAsync());

    private async Task<T> ReadAsync<T>(Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }
}
