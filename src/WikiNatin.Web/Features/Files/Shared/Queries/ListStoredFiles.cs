using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

public record ListStoredFilesQuery(IReadOnlyCollection<long> PageIds, long UserId);

// IsInText is an image in the newest text or an older one. Otherwise, it is an attachment.
public record StoredFileOfPage(long PageId, long FileId, string Name, long Size, string StorageKey, bool IsInText);

public class ListStoredFilesHandler(WikiDbContext db)
{
    // The files of many pages at once. Leaves out the pages the user can't view.
    public async Task<IReadOnlyList<StoredFileOfPage>> HandleAsync(ListStoredFilesQuery query, CancellationToken cancellationToken)
    {
        var ids = query.PageIds.ToArray();
        var visible = db.AccessInSpaces(query.UserId, null).Select(access => access.NodeId);
        return await db.PageFiles
            .Where(file => ids.Contains(file.NodeId) && visible.Contains(file.NodeId))
            .OrderBy(file => file.File.Name)
            .ThenBy(file => file.FileId)
            .Select(file => new StoredFileOfPage(
                file.NodeId, file.FileId, file.File.Name, file.File.Size, file.File.StorageKey, file.IsInText))
            .ToListAsync(cancellationToken);
    }
}
