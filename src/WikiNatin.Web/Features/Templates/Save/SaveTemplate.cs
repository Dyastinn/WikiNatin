using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Pages;

namespace WikiNatin.Web.Features.Templates;

// Makes a template of the newest version of a page. A template with the same name gets this text.
public record SaveTemplateCommand(long PageId, string Name, long UserId);

public enum SaveTemplateResult
{
    Saved,
    PageNotFound,
    TooMany,
}

public class SaveTemplateHandler(
    WikiDbContext db,
    GetPageTextHandler getText,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<SaveTemplateHandler> logger)
{
    // They are all shown together on a new page.
    public const int MaxTemplates = 50;

    public async Task<SaveTemplateResult> HandleAsync(SaveTemplateCommand command, CancellationToken cancellationToken)
    {
        var page = await getText.HandleAsync(new GetPageTextQuery(command.PageId, command.UserId), cancellationToken);
        if (page is null)
        {
            return SaveTemplateResult.PageNotFound;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Otherwise two Admins who save at once could make the same name, or one too many.
        await db.Database.ExecuteSqlAsync($"LOCK TABLE page_templates IN SHARE ROW EXCLUSIVE MODE", cancellationToken);
        var name = command.Name.Trim();
        var template = await db.PageTemplates.SingleOrDefaultAsync(old => old.Name == name, cancellationToken);
        if (template is null)
        {
            if (await db.PageTemplates.CountAsync(cancellationToken) >= MaxTemplates)
            {
                return SaveTemplateResult.TooMany;
            }

            template = new PageTemplate { Name = name, Html = "", UpdatedAt = default };
            db.PageTemplates.Add(template);
        }

        template.Html = page.Html;
        template.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.UserId, AuditAction.TemplateSaved, name, text["Audit.TemplateFrom", page.Title]),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation(
            "User {UserId} saved page {PageId} as template {TemplateId}.", command.UserId, command.PageId, template.Id);
        return SaveTemplateResult.Saved;
    }
}
