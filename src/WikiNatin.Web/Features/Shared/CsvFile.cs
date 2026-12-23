using System.Text;

namespace WikiNatin.Web.Features.Shared;

// A table as a file that Excel opens.
public static class CsvFile
{
    public const string ContentType = "text/csv";

    // About what Excel can open.
    public const int MaxRows = 1_000_000;

    public static byte[] Create(IEnumerable<IEnumerable<string>> rows)
    {
        var csv = new StringBuilder();
        foreach (var row in rows)
        {
            csv.AppendJoin(',', row.Select(GetCell)).Append("\r\n");
        }

        // Excel only reads letters such as ñ right with these bytes in front.
        return [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    // People type things like "=1+1", and Excel would run it. With ' in front, it is text.
    private static string GetCell(string value)
    {
        var safe = value.Length > 0 && "=+-@\t\r".Contains(value[0]) ? $"'{value}" : value;
        return $"\"{safe.Replace("\"", "\"\"")}\"";
    }
}
