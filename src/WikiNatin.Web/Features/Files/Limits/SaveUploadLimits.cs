using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

public record SaveUploadLimitsCommand(int MaxMegabytes, int MaxFiles, string Types, long UserId);

public enum SaveUploadLimitsResult
{
    Saved,

    // Below 1, or above what the server allows.
    SizeNotAllowed,
    TypesNotValid,
}

// They count from the next upload. Files that are already there stay.
public class SaveUploadLimitsHandler(
    WikiDbContext db, IOptions<FileSettings> settings, ILogger<SaveUploadLimitsHandler> logger)
{
    public async Task<SaveUploadLimitsResult> HandleAsync(SaveUploadLimitsCommand command, CancellationToken cancellationToken)
    {
        if (command.MaxMegabytes < 1 || command.MaxMegabytes > settings.Value.MaxMegabytes)
        {
            return SaveUploadLimitsResult.SizeNotAllowed;
        }

        var list = FileType.ParseList(command.Types);
        if (list.Count == 0 || !list.All(FileType.IsEnding))
        {
            return SaveUploadLimitsResult.TypesNotValid;
        }

        var types = string.Join(' ', list);
        await db.FileLimits.ExecuteUpdateAsync(set => set
            .SetProperty(limits => limits.MaxMegabytes, command.MaxMegabytes)
            .SetProperty(limits => limits.MaxFiles, command.MaxFiles)
            .SetProperty(limits => limits.Types, types), cancellationToken);
        logger.LogInformation("User {UserId} set the upload limits to {Megabytes} MB, {Files} files on a page, and {Types}.",
            command.UserId, command.MaxMegabytes, command.MaxFiles, types);
        return SaveUploadLimitsResult.Saved;
    }
}
