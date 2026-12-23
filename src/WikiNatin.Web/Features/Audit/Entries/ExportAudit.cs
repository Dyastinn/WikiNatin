using System.Globalization;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Audit;

public record ExportAuditQuery;

public class ExportAuditHandler(ListAuditHandler listAudit, IStringLocalizer text)
{
    // The whole log as a CSV file. Only for an Admin.
    public async Task<byte[]> HandleAsync(ExportAuditQuery query, CancellationToken cancellationToken)
    {
        var entries = await listAudit.HandleAsync(new ListAuditQuery(null, null, 1, CsvFile.MaxRows), cancellationToken);
        string[] names =
        [
            text["Audit.WhenUtc"].Value, text["Audit.Who"].Value, text["Audit.What"].Value,
            text["Audit.On"].Value, text["Audit.Details"].Value,
        ];
        return CsvFile.Create(entries.Items
            .Select(entry => new[]
            {
                entry.At.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                entry.Actor.Length == 0 ? text["Audit.Server"].Value : entry.Actor,
                text[$"Audit.{entry.Action}"].Value,
                entry.Subject,
                entry.Details,
            })
            .Prepend(names));
    }
}
