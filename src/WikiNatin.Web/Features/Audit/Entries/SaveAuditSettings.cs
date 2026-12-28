using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Audit;

public record SaveAuditSettingsCommand(int KeepYears, long UserId);

public class SaveAuditSettingsHandler(
    WikiDbContext db,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<SaveAuditSettingsHandler> logger)
{
    // At least a year, so nobody can empty the log to hide something they just did.
    public static readonly IReadOnlyList<int> Choices = [1, 2, 3, 5, 10];

    // Fewer years delete the older entries right away. False when it isn't one of the choices.
    public async Task<bool> HandleAsync(SaveAuditSettingsCommand command, CancellationToken cancellationToken)
    {
        if (!Choices.Contains(command.KeepYears))
        {
            return false;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var settings = await db.AuditSettings.SingleAsync(cancellationToken);
        var before = settings.KeepYears;
        if (before != command.KeepYears)
        {
            settings.KeepYears = command.KeepYears;
            await db.SaveChangesAsync(cancellationToken);
            await recordAudit.HandleAsync(
                new RecordAuditCommand(
                    command.UserId, AuditAction.AuditSettingsChanged, "", text["Audit.Change", text["Audit.KeepYears"], before, command.KeepYears]),
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} set the audit log to {Years} years.", command.UserId, command.KeepYears);
        return true;
    }
}
