using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Comments;

public record DeleteCommentCommand(long Id, long UserId);

public class DeleteCommentHandler(WikiDbContext db, GetCommentHandler getComment, ILogger<DeleteCommentHandler> logger)
{
    // Returns the page it was on.
    public async Task<long> HandleAsync(DeleteCommentCommand command, CancellationToken cancellationToken)
    {
        var comment = await getComment.HandleAsync(new GetCommentQuery(command.Id, command.UserId), cancellationToken);
        await db.Comments
            .Where(item => item.Id == command.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.DeletedAt, DateTimeOffset.UtcNow), cancellationToken);
        logger.LogInformation(
            "User {UserId} deleted comment {CommentId} on page {PageId}.", command.UserId, comment.Id, comment.PageId);
        return comment.PageId;
    }
}
