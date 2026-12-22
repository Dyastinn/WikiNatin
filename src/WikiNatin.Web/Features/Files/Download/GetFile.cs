using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

public record GetFileQuery(long Id, long UserId);

public record FileDetails(string Name, string ContentType, string StorageKey);

public class GetFileHandler(WikiDbContext db)
{
    // Null when there is no such file, or the user can't view any page that has it. Nobody can tell which of the two.
    public Task<FileDetails?> HandleAsync(GetFileQuery query, CancellationToken cancellationToken) =>
        db.PageFiles
            .Where(file => file.FileId == query.Id && db.AccessToNode(query.UserId, file.NodeId) != AccessLevel.None)
            .Select(file => new FileDetails(file.File.Name, file.File.ContentType, file.File.StorageKey))
            .FirstOrDefaultAsync(cancellationToken);
}
