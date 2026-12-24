using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

// What can be uploaded now.
public record UploadLimits(int MaxMegabytes, int MaxFiles, IReadOnlyList<string> Types)
{
    public long MaxBytes => MaxMegabytes * FileSize.Megabyte;
}

public class GetUploadLimitsHandler(WikiDbContext db, IOptions<FileSettings> settings)
{
    public async Task<UploadLimits> HandleAsync(CancellationToken cancellationToken)
    {
        var saved = await db.FileLimits.AsNoTracking().SingleAsync(cancellationToken);

        // The highest size of the server can be lowered after an Admin chose a bigger one.
        return new UploadLimits(
            Math.Min(saved.MaxMegabytes, settings.Value.MaxMegabytes), saved.MaxFiles, FileType.ParseList(saved.Types));
    }
}
