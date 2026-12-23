using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Search;

public record DeleteSearchCommand(string Words, long UserId);

public class DeleteSearchHandler(WikiDbContext db, RecordAuditHandler recordAudit, ILogger<DeleteSearchHandler> logger)
{
    // Really deletes every search for these words, for example when someone typed a password. The logs don't say them.
    public async Task HandleAsync(DeleteSearchCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var count = await db.SearchRecords.Where(record => record.Words == command.Words).ExecuteDeleteAsync(cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.UserId, AuditAction.SearchesDeleted, "", $"Times searched: {count}"), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} deleted {Count} recorded searches.", command.UserId, count);
    }
}
