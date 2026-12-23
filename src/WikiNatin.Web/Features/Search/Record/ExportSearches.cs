using System.Globalization;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Search;

public record ExportSearchesQuery(long UserId);

public class ExportSearchesHandler(ListSearchesHandler listSearches, IStringLocalizer text, ILogger<ExportSearchesHandler> logger)
{
    // All recorded searches as a CSV file. Only for an Admin.
    public async Task<byte[]> HandleAsync(ExportSearchesQuery query, CancellationToken cancellationToken)
    {
        var searches = await listSearches.HandleAsync(
            new ListSearchesQuery(null, null, 1, CsvFile.MaxRows), cancellationToken);
        logger.LogInformation("User {UserId} exported {Count} recorded searches.", query.UserId, searches.Total);
        string[] names =
        [
            text["Search.RecordWords"].Value, text["Search.RecordCount"].Value, text["Search.RecordLast"].Value,
            text["Search.RecordResult"].Value, text["Search.RecordPage"].Value,
        ];
        return CsvFile.Create(searches.Items
            .Select(search => new[]
            {
                search.Words,
                search.Times.ToString(CultureInfo.InvariantCulture),
                search.LastOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                GetResult(search.Outcome),
                search.PageTitle ?? "",
            })
            .Prepend(names));
    }

    private string GetResult(SearchOutcome outcome) => outcome switch
    {
        SearchOutcome.Nothing => text["Search.RecordNothing"].Value,
        SearchOutcome.NotOpened => text["Search.RecordNotOpened"].Value,
        _ => text["Search.RecordOpened"].Value,
    };
}
