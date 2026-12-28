using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

public record GetFileQuery(long Id, long UserId);

public record FileDetails(string Name, string ContentType, string StorageKey);

public class GetFileHandler(WikiDbContext db)
{
    // Null when there is no such file, or the user can't open it. Nobody can tell which of the two.
    public async Task<FileDetails?> HandleAsync(GetFileQuery query, CancellationToken cancellationToken) =>
        await FindAsync(db.OnViewablePage(query.UserId), query.Id, cancellationToken)
            ?? await FindAsync(db.OnViewableSpace(query.UserId), query.Id, cancellationToken)
            ?? await FindAsync(db.OfPeople(), query.Id, cancellationToken)
            ?? await FindAsync(db.NotSavedYet(query.UserId), query.Id, cancellationToken);

    private static Task<FileDetails?> FindAsync(IQueryable<StoredFile> files, long id, CancellationToken cancellationToken) =>
        files
            .Where(file => file.Id == id)
            .Select(file => new FileDetails(file.Name, file.ContentType, file.StorageKey))
            .SingleOrDefaultAsync(cancellationToken);
}
