using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Audit;

// Never put passwords, emails, page text, comments or searched words in it. Without an actor, it was a command on the server.
public record RecordAuditCommand(long? ActorId, AuditAction Action, string Subject, string Details = "");

public class RecordAuditHandler(WikiDbContext db)
{
    // Call it inside the transaction of the change, just before the commit. Then neither is saved without the other.
    public async Task HandleAsync(RecordAuditCommand command, CancellationToken cancellationToken)
    {
        var name = command.ActorId is null
            ? null
            : await db.Users.Where(user => user.Id == command.ActorId).Select(user => user.Name).SingleOrDefaultAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        db.AuditEntries.Add(new AuditEntry
        {
            At = now,
            ActorId = command.ActorId,
            ActorName = Cut(name ?? "", 200),
            Action = command.Action,
            Subject = Cut(command.Subject, 500),
            Details = Cut(command.Details, 2000),
        });
        await db.SaveChangesAsync(cancellationToken);

        var years = await db.AuditSettings.Select(settings => settings.KeepYears).SingleAsync(cancellationToken);
        await db.AuditEntries.Where(entry => entry.At < now.AddYears(-years)).ExecuteDeleteAsync(cancellationToken);
    }

    // Postgres refuses half of an emoji, which cutting could leave.
    private static string Cut(string text, int length) =>
        text.Length <= length
            ? text
            : text[..(char.IsHighSurrogate(text[length - 2]) ? length - 2 : length - 1)] + "…";
}
