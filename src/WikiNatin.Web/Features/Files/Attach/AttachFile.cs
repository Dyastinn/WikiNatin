using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Files;

// Adds a file to a page.
public record AttachFileCommand(long PageId, long UserId, string Name, Stream Content);

public class AttachFileHandler(
    WikiDbContext db, RequireAccessHandler requireAccess, GetUploadLimitsHandler getLimits, StoreFileHandler storeFile)
{
    public async Task<StoreFileStatus> HandleAsync(AttachFileCommand command, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.PageId), AccessLevel.Edit), cancellationToken);
        if (place.Kind != NodeKind.Page)
        {
            throw new NoAccessException(canView: false);
        }

        var limits = await getLimits.HandleAsync(cancellationToken);
        if (await db.PageFiles.CountAsync(file => file.NodeId == command.PageId && !file.IsInText, cancellationToken) >= limits.MaxFiles)
        {
            return StoreFileStatus.TooManyFiles;
        }

        var result = await storeFile.HandleAsync(
            new StoreFileCommand(command.UserId, command.Name, command.Content, limits, command.PageId), cancellationToken);
        return result.Status;
    }
}
