using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Pages;

// Without a number, the newest revision.
public record GetPageQuery(long Id, int? RevisionNumber = null);

public record PageDetails(
    long Id, long SpaceId, string SpaceName, long? SectionId, int RevisionNumber, string Title, string Html, DateTimeOffset EditedAt);

public class GetPageHandler(WikiDbContext db)
{
    // Null when the page, its space or the revision doesn't exist or is deleted.
    public Task<PageDetails?> HandleAsync(GetPageQuery query, CancellationToken cancellationToken) =>
        db.PageRevisions
            .Where(revision => revision.NodeId == query.Id)
            .Where(revision => query.RevisionNumber == null || revision.Number == query.RevisionNumber)
            .OrderByDescending(revision => revision.Number)
            .Select(revision => new PageDetails(
                revision.NodeId,
                revision.Node.SpaceId,
                revision.Node.Space.Name,
                revision.Node.ParentId,
                revision.Number,
                revision.Title,
                revision.Html,
                revision.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);
}
