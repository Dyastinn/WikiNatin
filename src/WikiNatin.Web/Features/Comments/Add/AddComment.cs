using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Comments;

// ReplyToId is the comment it answers.
public record AddCommentCommand(long PageId, long UserId, string Text, long? ReplyToId = null);

public class AddCommentHandler(WikiDbContext db, RequireAccessHandler requireAccess, ILogger<AddCommentHandler> logger)
{
    // Together they would make the page long and slow. People can start a new comment then.
    public const int MaxReplies = 100;

    // Who can view a page can say something about it. Returns the id.
    public async Task<long> HandleAsync(AddCommentCommand command, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.PageId), AccessLevel.View), cancellationToken);
        if (place.Kind != NodeKind.Page)
        {
            throw new NoAccessException(canView: false);
        }

        if (command.ReplyToId is not null)
        {
            // Also when it was deleted in the meantime, so nobody loses the reply they wrote.
            var replies = await db.Comments.IgnoreQueryFilters()
                .Where(comment => comment.Id == command.ReplyToId && comment.NodeId == command.PageId && comment.ReplyToId == null)
                .Select(comment => (int?)comment.Replies.Count(reply => reply.DeletedAt == null))
                .SingleOrDefaultAsync(cancellationToken);
            if (replies is null or >= MaxReplies)
            {
                throw new NoAccessException(canView: false);
            }
        }

        var comment = new Comment
        {
            NodeId = command.PageId,
            ReplyToId = command.ReplyToId,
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
