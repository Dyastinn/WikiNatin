using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Audit;

// Without actions, all of them. Filter is a part of a name or the details.
public record ListAuditQuery(IReadOnlyCollection<AuditAction>? Actions, string? Filter, int Page, int Size);

public record AuditSummary(DateTimeOffset At, string Actor, AuditAction Action, string Subject, string Details);

public class ListAuditHandler(WikiDbContext db)
{
    // Only for an Admin: it names pages and people that others may not see. The newest first.
    public async Task<CountedList<AuditSummary>> HandleAsync(ListAuditQuery query, CancellationToken cancellationToken)
    {
        // Old ones are only deleted when something new is recorded, which can take a while in a quiet wiki.
        var years = await db.AuditSettings.Select(settings => settings.KeepYears).SingleAsync(cancellationToken);
        var oldest = DateTimeOffset.UtcNow.AddYears(-years);
        var entries = db.AuditEntries.Where(entry => entry.At >= oldest);
        if (query.Actions is not null)
        {
            entries = entries.Where(entry => query.Actions.Contains(entry.Action));
        }

        foreach (var word in LikePatterns.From(query.Filter))
        {
            entries = entries.Where(entry => EF.Functions.ILike(entry.ActorName, word, LikePatterns.Escape)
                || EF.Functions.ILike(entry.Subject, word, LikePatterns.Escape)
                || EF.Functions.ILike(entry.Details, word, LikePatterns.Escape));
        }

        return await entries
            .OrderByDescending(entry => entry.Id)
            .Select(entry => new AuditSummary(entry.At, entry.ActorName, entry.Action, entry.Subject, entry.Details))
            .ToCountedListAsync(query.Page, query.Size, cancellationToken);
    }
}
