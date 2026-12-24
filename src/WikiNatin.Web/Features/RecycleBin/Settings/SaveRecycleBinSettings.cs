using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.RecycleBin;

// IsConfirmed is that the Admin saw how many items this deletes for good.
public record SaveRecycleBinSettingsCommand(int KeepDays, bool IsConfirmed, long UserId);

// Without IsSaved, nothing changed. ExpiredCount is then how many items of the bin would be deleted for good right away.
public record SaveRecycleBinSettingsResult(bool IsSaved, int ExpiredCount = 0);

public class SaveRecycleBinSettingsHandler(
    WikiDbContext db,
    RecordAuditHandler recordAudit,
    DeleteExpiredHandler deleteExpired,
    IStringLocalizer text,
    ILogger<SaveRecycleBinSettingsHandler> logger)
{
    // At least a week, to notice that something is missing.
    public static readonly IReadOnlyList<int> Choices = [7, 30, 90, 180, 365];

    // Only for an Admin (Program.cs). Null when it isn't one of the choices.
    public async Task<SaveRecycleBinSettingsResult?> HandleAsync(
        SaveRecycleBinSettingsCommand command, CancellationToken cancellationToken)
    {
        if (!Choices.Contains(command.KeepDays))
        {
            return null;
        }

        var settings = await db.RecycleBinSettings.SingleAsync(cancellationToken);
        var before = settings.KeepDays;
        if (before == command.KeepDays)
        {
            return new SaveRecycleBinSettingsResult(true);
        }

        if (command.KeepDays < before && !command.IsConfirmed)
        {
            var count = await CountExpiredAsync(command.KeepDays, cancellationToken);
            if (count > 0)
            {
                return new SaveRecycleBinSettingsResult(false, count);
            }
        }

        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            settings.KeepDays = command.KeepDays;
            await db.SaveChangesAsync(cancellationToken);
            await recordAudit.HandleAsync(
                new RecordAuditCommand(
                    command.UserId,
                    AuditAction.RecycleBinSettingsChanged,
                    "",
                    text["Audit.Change", text["RecycleBin.KeepDays"], before, command.KeepDays]),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        logger.LogInformation("User {UserId} set the recycle bin to {Days} days.", command.UserId, command.KeepDays);
        if (command.IsConfirmed)
        {
            await deleteExpired.HandleAsync(new DeleteExpiredCommand(command.UserId), cancellationToken);
        }

        return new SaveRecycleBinSettingsResult(true);
    }

    // As many as the bin lists.
    private async Task<int> CountExpiredAsync(int days, CancellationToken cancellationToken)
    {
        var before = DateTimeOffset.UtcNow.AddDays(-days);
        return await db.Spaces.IgnoreQueryFilters().CountAsync(space => space.DeletedAt < before, cancellationToken)
            + await db.Nodes.IgnoreQueryFilters().WhereDeletedByItself()
                .CountAsync(node => node.DeletedAt < before, cancellationToken);
    }
}
