using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using SkiaSharp;

namespace WikiNatin.IntegrationTests;

public static class TestFiles
{
    // 8 by 4 pixels.
    public static byte[] CreateImage(SKEncodedImageFormat format)
    {
        using var image = new SKBitmap(8, 4);
        image.Erase(SKColors.Teal);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    // Sends a file the way a form or the editor does.
    public static async Task<HttpResponseMessage> UploadAsync(this HttpClient client, string address, string name, byte[] content)
    {
        var token = Regex.Match(
            await client.GetStringAsync("/password"), "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("text/html"); // Never believed.
        return await client.PostAsync(address, new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { file, "Upload", name },
        });
    }
}
