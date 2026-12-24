namespace WikiNatin.Web.Features.Files;

// What we know about a kind of file: the type to send it as, and how its content starts.
public static class FileType
{
    private const string Office = "application/vnd.openxmlformats-officedocument.";
    private const string OpenDocument = "application/vnd.oasis.opendocument.";

    private static readonly byte[] Zip = [0x50, 0x4B, 0x03, 0x04];

    private static readonly Dictionary<string, (string ContentType, byte[]? Start)> Known = new()
    {
        ["pdf"] = ("application/pdf", "%PDF-"u8.ToArray()),
        ["docx"] = (Office + "wordprocessingml.document", Zip),
        ["xlsx"] = (Office + "spreadsheetml.sheet", Zip),
        ["pptx"] = (Office + "presentationml.presentation", Zip),
        ["odt"] = (OpenDocument + "text", Zip),
        ["ods"] = (OpenDocument + "spreadsheet", Zip),
        ["odp"] = (OpenDocument + "presentation", Zip),
        ["zip"] = ("application/zip", Zip),
        ["7z"] = ("application/x-7z-compressed", [0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C]),
        ["txt"] = ("text/plain", null),
        ["md"] = ("text/plain", null),
        ["log"] = ("text/plain", null),
        ["csv"] = ("text/csv", null),
    };

    // "PDF, .docx" gives pdf and docx.
    public static IReadOnlyList<string> ParseList(string types) =>
        [.. types.ToLowerInvariant().Split((char[])[' ', ',', '.', ';', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Distinct()];

    public static bool IsEnding(string text) => text.Length <= 10 && text.All(char.IsAsciiLetterOrDigit);

    public static bool IsImage(string extension) => extension is "png" or "jpg" or "jpeg" or "gif" or "webp";

    // Never text/html or an image that can hold scripts, also when an Admin allows such files: those are sent as unknown.
    public static string GetContentType(string extension) => extension switch
    {
        "jpg" or "jpeg" => "image/jpeg",
        "png" or "gif" or "webp" => $"image/{extension}",
        _ => Known.TryGetValue(extension, out var type) ? type.ContentType : "application/octet-stream",
    };

    // False when the content isn't what the name says, such as a program renamed to .pdf. Images are checked by
    // ImageCleaner. For kinds that an Admin added, there is nothing to check.
    public static bool Matches(string extension, ReadOnlySpan<byte> start) =>
        !Known.TryGetValue(extension, out var type)
        || (type.Start is null ? !start.Contains((byte)0) : start.StartsWith(type.Start));
}
