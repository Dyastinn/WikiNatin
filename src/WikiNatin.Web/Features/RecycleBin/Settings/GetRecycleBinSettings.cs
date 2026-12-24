using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.RecycleBin;

public class GetRecycleBinSettingsHandler(WikiDbContext db)
{
    // For how many days deleted things are kept.
    public Task<int> HandleAsync(CancellationToken cancellationToken) =>
        db.RecycleBinSettings.Select(settings => settings.KeepDays).SingleAsync(cancellationToken);
}
