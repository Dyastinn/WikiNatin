using System.Globalization;

namespace WikiNatin.Web.Features.Files;

public static class FileSize
{
    public const long Megabyte = 1024 * 1024;

    // Such as "812 KB" or "1.4 MB".
    public static string Format(long bytes) => bytes < Megabyte
        ? $"{Math.Max(1, (bytes + 512) / 1024)} KB"
        : string.Create(CultureInfo.InvariantCulture, $"{(double)bytes / Megabyte:0.#} MB");
}
