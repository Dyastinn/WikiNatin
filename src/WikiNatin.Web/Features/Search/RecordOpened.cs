using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Search;

public record RecordOpenedCommand(Guid SearchId, long PageId);

public class RecordOpenedHandler(WikiDbContext db)
{
    // Remembers which page someone opened from the results. Call it only after checking that they can view the page.
    // An old link, or one that someone made up, changes nothing.
    public Task HandleAsync(RecordOpenedCommand command, CancellationToken cancellationToken)
    {
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        return db.SearchRecords
            .Where(record => record.Id == command.SearchId && record.SearchedOn >= yesterday)
            .ExecuteUpdateAsync(set => set.SetProperty(record => record.OpenedPageId, command.PageId), cancellationToken);
    }
}
