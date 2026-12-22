using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Pages;

// Without a number, the newest revision.
public record GetPageQuery(long Id, int? RevisionNumber = null);

// EditedBy is null for revisions from before accounts.
public record PageDetails(
    long Id, long SpaceId, string SpaceName, long? SectionId, int RevisionNumber, string Title, string Html,
    DateTimeOffset EditedAt, Person? EditedBy);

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
                revision.CreatedAt,
                revision.Author == null ? null : new Person(revision.Author.Id, revision.Author.Name)))
            .FirstOrDefaultAsync(cancellationToken);
}
