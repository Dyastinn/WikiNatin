using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Comments;

public record DeleteCommentCommand(long Id, long UserId);

public class DeleteCommentHandler(
    WikiDbContext db,
    GetCommentHandler getComment,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<DeleteCommentHandler> logger)
{
    // Returns the page it was on.
    public async Task<long> HandleAsync(DeleteCommentCommand command, CancellationToken cancellationToken)
    {
        var comment = await getComment.HandleAsync(new GetCommentQuery(command.Id, command.UserId), cancellationToken);
        var names = await db.Comments
            .Where(item => item.Id == command.Id)
            .Select(item => new { Space = item.Node.Space.Name, Page = item.Node.Title, Author = item.Author.Name })
            .SingleAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Comments
            .Where(item => item.Id == command.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.DeletedAt, DateTimeOffset.UtcNow), cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(
                command.UserId, AuditAction.CommentDeleted, $"{names.Space} › {names.Page}", text["Audit.CommentBy", names.Author]),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation(
            "User {UserId} deleted comment {CommentId} on page {PageId}.", command.UserId, comment.Id, comment.PageId);
        return comment.PageId;
    }
}
