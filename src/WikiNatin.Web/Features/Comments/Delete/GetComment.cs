using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Comments;

public record GetCommentQuery(long Id, long UserId);

public record CommentDetails(long Id, long PageId, string Text, long AuthorId);

public class GetCommentHandler(WikiDbContext db, RequireAccessHandler requireAccess)
{
    // A comment the user may delete: their own, or any on a page they manage. Otherwise, it ends the request.
    public async Task<CommentDetails> HandleAsync(GetCommentQuery query, CancellationToken cancellationToken)
    {
        var comment = await db.Comments
            .Where(comment => comment.Id == query.Id)
            .Select(comment => new CommentDetails(comment.Id, comment.NodeId, comment.Text, comment.AuthorId))
            .SingleOrDefaultAsync(cancellationToken) ?? throw new NoAccessException(canView: false);
        await requireAccess.HandleAsync(
            new RequireAccessQuery(
                query.UserId,
                AccessPlace.ForNode(comment.PageId),
                comment.AuthorId == query.UserId ? AccessLevel.View : AccessLevel.Manage),
            cancellationToken);
        return comment;
    }
}
