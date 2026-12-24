using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

public record ListFilesQuery(long PageId, long UserId);

public record FileSummary(long Id, string Name, long Size, string AddedBy, DateTimeOffset AddedAt);

public class ListFilesHandler(WikiDbContext db)
{
    // Not split into pages: PutFilesHandler allows a limited number.
    public async Task<IReadOnlyList<FileSummary>> HandleAsync(ListFilesQuery query, CancellationToken cancellationToken) =>
        await db.PageFiles
            .Where(file => file.NodeId == query.PageId && !file.IsInText && db.AccessToNode(query.UserId, file.NodeId) != AccessLevel.None)
            .OrderBy(file => file.File.Name)
            .ThenBy(file => file.FileId)
            .Select(file => new FileSummary(file.FileId, file.File.Name, file.File.Size, file.AddedBy.Name, file.AddedAt))
            .ToListAsync(cancellationToken);
}
