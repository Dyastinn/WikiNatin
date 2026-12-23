using System.Globalization;
using System.Text;
using Microsoft.Extensions.Localization;

namespace WikiNatin.Web.Features.Search;

public record ExportSearchesQuery(long UserId);

public class ExportSearchesHandler(ListSearchesHandler listSearches, IStringLocalizer text, ILogger<ExportSearchesHandler> logger)
{
    // About what Excel can open.
    private const int MaxRows = 1_000_000;

    // All recorded searches as a CSV file. Only for an Admin.
    public async Task<byte[]> HandleAsync(ExportSearchesQuery query, CancellationToken cancellationToken)
    {
        var searches = await listSearches.HandleAsync(
            new ListSearchesQuery(null, null, 1, MaxRows), cancellationToken);
        var csv = new StringBuilder();
        AddLine(csv, text["Search.RecordWords"].Value, text["Search.RecordCount"].Value, text["Search.RecordLast"].Value,
            text["Search.RecordResult"].Value, text["Search.RecordPage"].Value);
        foreach (var search in searches.Items)
        {
            AddLine(csv,
                search.Words,
                search.Times.ToString(CultureInfo.InvariantCulture),
                search.LastOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                GetResult(search.Outcome),
                search.PageTitle ?? "");
        }

        logger.LogInformation("User {UserId} exported {Count} recorded searches.", query.UserId, searches.Total);

        // Excel only reads letters such as ñ right with these bytes in front.
        return [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private string GetResult(SearchOutcome outcome) => outcome switch
    {
        SearchOutcome.Nothing => text["Search.RecordNothing"].Value,
        SearchOutcome.NotOpened => text["Search.RecordNotOpened"].Value,
        _ => text["Search.RecordOpened"].Value,
    };

    private static void AddLine(StringBuilder csv, params string[] cells) =>
        csv.AppendJoin(',', cells.Select(GetCell)).Append("\r\n");

    // Anyone can search for "=1+1", and Excel would run it. With ' in front, it is text.
    private static string GetCell(string value)
    {
        var safe = value.Length > 0 && "=+-@\t\r".Contains(value[0]) ? $"'{value}" : value;
        return $"\"{safe.Replace("\"", "\"\"")}\"";
    }
}
