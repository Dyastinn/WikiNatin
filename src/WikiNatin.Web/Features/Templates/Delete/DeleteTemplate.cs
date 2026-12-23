using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Templates;

public record DeleteTemplateCommand(long Id, long UserId);

public class DeleteTemplateHandler(WikiDbContext db, ILogger<DeleteTemplateHandler> logger)
{
    // Really deletes it. Pages made with it stay as they are. False when it was already gone.
    public async Task<bool> HandleAsync(DeleteTemplateCommand command, CancellationToken cancellationToken)
    {
        var isDeleted = await db.PageTemplates.Where(template => template.Id == command.Id).ExecuteDeleteAsync(cancellationToken) > 0;
        if (isDeleted)
        {
            logger.LogInformation("User {UserId} deleted template {TemplateId}.", command.UserId, command.Id);
        }

        return isDeleted;
    }
}
