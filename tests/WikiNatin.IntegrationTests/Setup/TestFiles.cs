using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using SkiaSharp;

namespace WikiNatin.IntegrationTests;

public static class TestFiles
{
    public static byte[] CreateImage(SKEncodedImageFormat format, int width = 8, int height = 4)
    {
        using var image = new SKBitmap(width, height);
        image.Erase(SKColors.Teal);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    // Sends a file the way a form or the editor does.
    public static async Task<HttpResponseMessage> UploadAsync(this HttpClient client, string address, string name, byte[] content,
        string field = "Upload", params (string Name, string Value)[] others)
    {
        var token = Regex.Match(
            await client.GetStringAsync("/account"), "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("text/html"); // Never believed.
        var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { file, field, name },
        };
        foreach (var other in others)
        {
            form.Add(new StringContent(other.Value), other.Name);
        }

        return await client.PostAsync(address, form);
    }

    // Like the edit screen: sends the file and saves the page with it. When the file is refused, that answer comes back
    // and the page isn't saved.
    public static async Task<HttpResponseMessage> AttachAsync(this HttpClient client, long page, string name, byte[] content)
    {
        var added = await client.UploadAsync($"/files/add?item={page}", name, content);
        if (added.StatusCode != HttpStatusCode.OK)
        {
            return added;
        }

        var file = JsonDocument.Parse(await added.Content.ReadAsStringAsync()).RootElement;
        return await client.SaveAgainAsync(page, ("NewFileIds", $"{file.GetProperty("id")}"));
    }

    public static Task<HttpResponseMessage> RemoveFileAsync(this HttpClient client, long page, long file) =>
        client.SaveAgainAsync(page, ("RemovedFileIds", $"{file}"));

    // With the same title and text. Someone who can't open the form sends it anyway.
    private static async Task<HttpResponseMessage> SaveAgainAsync(
        this HttpClient client, long page, params (string Name, string Value)[] others)
    {
        var address = $"/pages/edit/{page}";
        var response = await client.GetAsync(address);
        var form = response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync() : "";
        var html = WebUtility.HtmlDecode(Regex.Match(form, "<textarea[^>]*>\\s*(.*?)</textarea>", RegexOptions.Singleline).Groups[1].Value);
        var title = WebUtility.HtmlDecode(Regex.Match(form, "name=\"Form.Title\"[^>]* value=\"([^\"]*)\"").Groups[1].Value);
        var number = Regex.Match(form, "name=\"RevisionNumber\" value=\"([0-9]+)\"").Groups[1].Value;
        return await client.PostAsync(address, new FormUrlEncodedContent(await client.AddTokenAsync("/account",
            [("Form.Title", title.Length > 0 ? title : "x"), ("Form.Html", html), ("RevisionNumber", number.Length > 0 ? number : "1"), .. others])));
    }
}
