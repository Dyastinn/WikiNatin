using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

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
    WikiDbContext db,
    IOptions<FileSettings> settings,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<SaveUploadLimitsHandler> logger)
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
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.FileLimits.ExecuteUpdateAsync(set => set
            .SetProperty(limits => limits.MaxMegabytes, command.MaxMegabytes)
            .SetProperty(limits => limits.MaxFiles, command.MaxFiles)
            .SetProperty(limits => limits.Types, types), cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(
                command.UserId, AuditAction.UploadLimitsChanged, "",
                text["Audit.UploadLimits", command.MaxMegabytes, command.MaxFiles, types]),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} set the upload limits to {Megabytes} MB, {Files} files on a page, and {Types}.",
            command.UserId, command.MaxMegabytes, command.MaxFiles, types);
        return SaveUploadLimitsResult.Saved;
    }
}
