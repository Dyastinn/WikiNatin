using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Comments;

public record ListCommentsQuery(long PageId, long UserId, int Page);

public record CommentSummary(long Id, string Text, Person Author, DateTimeOffset CreatedAt);

public class ListCommentsHandler(WikiDbContext db)
{
    // The newest first.
    public Task<PagedList<CommentSummary>> HandleAsync(ListCommentsQuery query, CancellationToken cancellationToken) =>
        db.Comments
            .Where(comment => comment.NodeId == query.PageId
                && db.AccessToNode(query.UserId, query.PageId) != AccessLevel.None)
            .OrderByDescending(comment => comment.Id)
            .Select(comment => new CommentSummary(
                comment.Id,
                comment.Text,
                new Person(comment.Author.Id, comment.Author.Name, comment.Author.PictureId),
                comment.CreatedAt))
            .ToPagedListAsync(query.Page, cancellationToken);
}
