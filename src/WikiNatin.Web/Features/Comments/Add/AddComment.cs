using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Comments;

public record AddCommentCommand(long PageId, long UserId, string Text);

public class AddCommentHandler(WikiDbContext db, RequireAccessHandler requireAccess, ILogger<AddCommentHandler> logger)
{
    // Who can view a page can say something about it. Returns the id.
    public async Task<long> HandleAsync(AddCommentCommand command, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.PageId), AccessLevel.View), cancellationToken);
        if (place.Kind != NodeKind.Page)
        {
            throw new NoAccessException(canView: false);
        }

        var comment = new Comment
        {
            NodeId = command.PageId,
            AuthorId = command.UserId,
            Text = command.Text.Trim(),
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Comments.Add(comment);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation(
            "User {UserId} added comment {CommentId} to page {PageId}.", command.UserId, comment.Id, command.PageId);
        return comment.Id;
    }
}
