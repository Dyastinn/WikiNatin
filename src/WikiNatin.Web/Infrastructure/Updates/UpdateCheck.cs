using System.Text.Json;
using System.Text.Json.Serialization;

namespace WikiNatin.Web.Infrastructure;

// Asks GitHub for the newest release. It only looks: an upgrade is always done by a person on the server.
// GitHub sees the address of the server and that it is a WikiNatin, and nothing else.
public class UpdateCheck(HttpClient http, NewVersion newVersion, ILogger<UpdateCheck> logger)
{
    // Without drafts and test versions.
    private const string NewestRelease = "https://api.github.com/repos/Dyastinn/WikiNatin/releases/latest";

    public async Task CheckAsync(string currentVersion, CancellationToken cancellationToken)
    {
        try
        {
            var release = await http.GetFromJsonAsync<Release>(NewestRelease, cancellationToken);
            newVersion.Number = FindNewer(currentVersion, release?.Tag);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested
            && error is HttpRequestException or OperationCanceledException or JsonException)
        {
            // Normal on a server without internet, so it is no error, and what was found before stays.
            logger.LogInformation("Couldn't ask GitHub for a new version: {Reason}", error.Message);
        }
    }

    // The tag is such as "v0.2.0". Only numbers get through, so nothing else from GitHub can end up on a page.
    public static string? FindNewer(string currentVersion, string? tag) =>
        Version.TryParse(tag?.TrimStart('v'), out var newest)
        && Version.TryParse(currentVersion, out var current)
        && newest > current
            ? newest.ToString()
            : null;

    private record Release([property: JsonPropertyName("tag_name")] string? Tag);
}
