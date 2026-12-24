using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Shortcuts;

public record IsPinnedQuery(long ItemId);

public class IsPinnedHandler(WikiDbContext db)
{
    public Task<bool> HandleAsync(IsPinnedQuery query, CancellationToken cancellationToken) =>
        db.PinnedItems.AnyAsync(pinned => pinned.NodeId == query.ItemId, cancellationToken);
}
