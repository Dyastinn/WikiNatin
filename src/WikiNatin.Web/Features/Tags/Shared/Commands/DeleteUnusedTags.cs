using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Tags;

// Call it in the transaction that took tags off a page, or deleted one.
public class DeleteUnusedTagsHandler(WikiDbContext db)
{
    public async Task HandleAsync(CancellationToken cancellationToken)
    {
        // One after the other, so nobody removes a tag as unused while someone else adds it. PutTags has the lock already.
        await db.LockTagsAsync(cancellationToken);

        // Without the filters, because deleted pages still count: they can be restored.
        await db.Tags
            .IgnoreQueryFilters()
            .Where(tag => !db.PageTags.Any(pageTag => pageTag.TagId == tag.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }
}
