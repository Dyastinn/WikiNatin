using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Pages;

public record GetDraftQuery(long UserId, DraftPlace Place);

public record DraftDetails(
    int RevisionNumber, string Title, string Html, IReadOnlyList<long> FileIds, IReadOnlyList<string> TagNames,
    DateTimeOffset UpdatedAt);

public class GetDraftHandler(WikiDbContext db)
{
    // Null when the user has no draft there.
    public Task<DraftDetails?> HandleAsync(GetDraftQuery query, CancellationToken cancellationToken) =>
        db.PageDrafts
            .Of(query.UserId, query.Place)
            .Select(draft => new DraftDetails(
                draft.RevisionNumber, draft.Title, draft.Html, draft.FileIds, draft.TagNames, draft.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken);
}
