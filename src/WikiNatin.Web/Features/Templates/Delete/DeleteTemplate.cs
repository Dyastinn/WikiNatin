using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Templates;

public record DeleteTemplateCommand(long Id, long UserId);

public class DeleteTemplateHandler(WikiDbContext db, RecordAuditHandler recordAudit, ILogger<DeleteTemplateHandler> logger)
{
    // Really deletes it. Pages made with it stay as they are. False when it was already gone.
    public async Task<bool> HandleAsync(DeleteTemplateCommand command, CancellationToken cancellationToken)
    {
        var name = await db.PageTemplates
            .Where(template => template.Id == command.Id).Select(template => template.Name).SingleOrDefaultAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var isDeleted = await db.PageTemplates.Where(template => template.Id == command.Id).ExecuteDeleteAsync(cancellationToken) > 0;
        if (isDeleted)
        {
            await recordAudit.HandleAsync(
                new RecordAuditCommand(command.UserId, AuditAction.TemplateDeleted, name ?? ""), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation("User {UserId} deleted template {TemplateId}.", command.UserId, command.Id);
        }

        return isDeleted;
    }
}
