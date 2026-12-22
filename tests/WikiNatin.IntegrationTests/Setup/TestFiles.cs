using System.Net.Http.Headers;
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
}
