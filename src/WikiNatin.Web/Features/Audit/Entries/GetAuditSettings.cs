using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Audit;

public class GetAuditSettingsHandler(WikiDbContext db)
{
    // For how many years entries are kept.
    public Task<int> HandleAsync(CancellationToken cancellationToken) =>
        db.AuditSettings.Select(settings => settings.KeepYears).SingleAsync(cancellationToken);
}
