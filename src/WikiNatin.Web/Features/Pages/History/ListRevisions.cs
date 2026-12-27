using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Pages;

public record ListRevisionsQuery(long PageId, int Page);

public record RevisionSummary(int Number, string Title, DateTimeOffset CreatedAt, Person? Author);

public class ListRevisionsHandler(WikiDbContext db)
{
    // Newest first. Checks nothing: whoever calls it already opened the page with GetPageHandler.
    public Task<PagedList<RevisionSummary>> HandleAsync(ListRevisionsQuery query, CancellationToken cancellationToken) =>
        db.PageRevisions
            .Where(revision => revision.NodeId == query.PageId)
            .OrderByDescending(revision => revision.Number)
            .Select(revision => new RevisionSummary(
                revision.Number,
                revision.Title,
                revision.CreatedAt,
                revision.Author == null ? null : new Person(revision.Author.Id, revision.Author.Name, revision.Author.PictureId)))
            .ToPagedListAsync(query.Page, cancellationToken);
}
