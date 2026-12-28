using System.Text.RegularExpressions;

namespace WikiNatin.IntegrationTests;

public static class FormPosts
{
    // Opens the page, then sends its form the way a browser does, with the antiforgery token.
    public static async Task<HttpResponseMessage> SubmitFormAsync(
        this HttpClient client, string address, params (string Name, string Value)[] fields) =>
        await client.PostAsync(address, new FormUrlEncodedContent(await client.AddTokenAsync(address, fields)));

    // The other way to send a form. ASP.NET checks less in this one, so tampering tests need it.
    public static async Task<HttpResponseMessage> SubmitMultipartFormAsync(
        this HttpClient client, string address, params (string Name, string Value)[] fields)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, value) in await client.AddTokenAsync(address, fields))
        {
            form.Add(new StringContent(value), name);
        }

        return await client.PostAsync(address, form);
    }

    public static async Task<IEnumerable<KeyValuePair<string, string>>> AddTokenAsync(
        this HttpClient client, string address, (string Name, string Value)[] fields)
    {
        var html = await client.GetStringAsync(address);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]* value=\"([^\"]+)\"").Groups[1].Value;
        return fields.Append(("__RequestVerificationToken", token))
            .Select(field => KeyValuePair.Create(field.Item1, field.Item2));
    }

    // For comparing two answers. The form to sign out, in the menu, has another token each time.
    public static async Task<string> ReadWithoutTokenAsync(this HttpResponseMessage response) =>
        Regex.Replace(
            await response.Content.ReadAsStringAsync(), "(?<=__RequestVerificationToken\"[^>]* value=\")[^\"]+", "");
}
