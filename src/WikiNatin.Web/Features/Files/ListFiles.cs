using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

public record ListFilesQuery(long PageId, long UserId);

public record FileSummary(long Id, string Name, long Size, string AddedBy, DateTimeOffset AddedAt);

// The attachments of a page (_FileList.cshtml). CanEdit shows the buttons to remove them.
public record FileList(long PageId, IReadOnlyList<FileSummary> Files, bool CanEdit);

public class ListFilesHandler(WikiDbContext db)
{
    // Not split into pages: AttachFileHandler allows a limited number.
    public async Task<IReadOnlyList<FileSummary>> HandleAsync(ListFilesQuery query, CancellationToken cancellationToken) =>
        await db.PageFiles
            .Where(file => file.NodeId == query.PageId && !file.IsInText && db.AccessToNode(query.UserId, file.NodeId) != AccessLevel.None)
            .OrderBy(file => file.File.Name)
            .ThenBy(file => file.FileId)
            .Select(file => new FileSummary(file.FileId, file.File.Name, file.File.Size, file.AddedBy.Name, file.AddedAt))
            .ToListAsync(cancellationToken);
}
