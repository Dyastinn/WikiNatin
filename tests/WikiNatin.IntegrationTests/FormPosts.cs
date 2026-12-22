using System.Text.RegularExpressions;

namespace WikiNatin.IntegrationTests;

public static class FormPosts
{
    // Opens the page, then sends its form the way a browser does, with the antiforgery token.
    public static async Task<HttpResponseMessage> SubmitFormAsync(
        this HttpClient client, string address, params (string Name, string Value)[] fields)
    {
        var html = await client.GetStringAsync(address);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;
        var values = fields.Append(("__RequestVerificationToken", token))
            .Select(field => KeyValuePair.Create(field.Item1, field.Item2));

        return await client.PostAsync(address, new FormUrlEncodedContent(values));
    }
}
