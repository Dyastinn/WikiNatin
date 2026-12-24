using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Comments;

public record ListCommentsQuery(long PageId, long UserId, int Page);

public record CommentSummary(long Id, string Text, Person Author, DateTimeOffset CreatedAt);

// Comment is null when it was deleted and still has replies.
public record CommentThread(long Id, CommentSummary? Comment, IReadOnlyList<CommentSummary> Replies);

public class ListCommentsHandler(WikiDbContext db)
{
    // The newest comments first, and under each its replies, the oldest first. A comment takes a limited number of replies
    // (AddCommentHandler), so those are not split into pages.
    public async Task<PagedList<CommentThread>> HandleAsync(ListCommentsQuery query, CancellationToken cancellationToken)
    {
        // The filter of comments would also hide the deleted ones that have replies. A deleted page gives no access.
        var comments = db.Comments.IgnoreQueryFilters()
            .Where(comment => comment.NodeId == query.PageId
                && db.AccessToNode(query.UserId, query.PageId) != AccessLevel.None);
        var threads = await comments
            .Where(comment => comment.ReplyToId == null
                && (comment.DeletedAt == null || comment.Replies.Any(reply => reply.DeletedAt == null)))
            .OrderByDescending(comment => comment.Id)
            .Select(comment => new
            {
                comment.Id,
                Comment = comment.DeletedAt == null
                ? new CommentSummary(
                    comment.Id,
                    comment.Text,
                    new Person(comment.Author.Id, comment.Author.Name, comment.Author.PictureId),
                    comment.CreatedAt)
                : null
            })
            .ToPagedListAsync(query.Page, cancellationToken);

        var ids = threads.Items.Select(thread => (long?)thread.Id).ToList();
        var replies = (await comments
            .Where(comment => ids.Contains(comment.ReplyToId) && comment.DeletedAt == null)
            .OrderBy(comment => comment.Id)
            .Select(comment => new
            {
                comment.ReplyToId,
                Reply = new CommentSummary(
                    comment.Id,
                    comment.Text,
                    new Person(comment.Author.Id, comment.Author.Name, comment.Author.PictureId),
                    comment.CreatedAt),
            })
            .ToListAsync(cancellationToken)).ToLookup(reply => reply.ReplyToId, reply => reply.Reply);
        return new PagedList<CommentThread>(
            [.. threads.Items.Select(thread => new CommentThread(thread.Id, thread.Comment, [.. replies[thread.Id]]))],
            threads.Page,
            threads.HasMore);
    }
}
