using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Pages;

public record GetPageQuery(long Id);

public record PageDetails(
    long Id, long SpaceId, string SpaceName, int RevisionNumber, string Title, string Html, DateTimeOffset EditedAt);

public class GetPageHandler(WikiDbContext db)
{
    // The newest revision. Null when the page or its space doesn't exist or is deleted.
    public Task<PageDetails?> HandleAsync(GetPageQuery query, CancellationToken cancellationToken) =>
        db.PageRevisions
            .Where(revision => revision.NodeId == query.Id)
            .OrderByDescending(revision => revision.Number)
            .Select(revision => new PageDetails(
                revision.NodeId,
                revision.Node.SpaceId,
                revision.Node.Space.Name,
                revision.Number,
                revision.Title,
                revision.Html,
                revision.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);
}
