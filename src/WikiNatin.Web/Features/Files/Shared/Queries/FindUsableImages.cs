using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

public record FindUsableImagesQuery(long UserId, IReadOnlySet<long> FileIds);

public class FindUsableImagesHandler(WikiDbContext db)
{
    // The ones the user can open. Saving a page opens its images to everyone who can view it, so others stay out of it.
    public async Task<IReadOnlySet<long>> HandleAsync(FindUsableImagesQuery query, CancellationToken cancellationToken)
    {
        if (query.FileIds.Count == 0)
        {
            return query.FileIds;
        }

        var found = await FindAsync(db.OnViewablePage(query.UserId), query.FileIds, cancellationToken);
        if (found.Count < query.FileIds.Count)
        {
            found.UnionWith(await FindAsync(db.NotSavedYet(query.UserId), query.FileIds, cancellationToken));
        }

        return found;
    }

    private static Task<HashSet<long>> FindAsync(
        IQueryable<StoredFile> files, IReadOnlySet<long> ids, CancellationToken cancellationToken) =>
        files
            .Where(file => ids.Contains(file.Id) && file.ContentType.StartsWith("image/"))
            .Select(file => file.Id)
            .ToHashSetAsync(cancellationToken);
}
