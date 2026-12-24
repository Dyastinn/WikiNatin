using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Tags;

public record ListPageTagsQuery(IReadOnlyCollection<long> PageIds, long UserId);

public record TagSummary(long Id, string Name);

public class ListPageTagsHandler(WikiDbContext db)
{
    // By page, only of pages the user can view. Not split into pages: a page has a limited number.
    public async Task<ILookup<long, TagSummary>> HandleAsync(ListPageTagsQuery query, CancellationToken cancellationToken) =>
        (await db.PageTags
            .Where(tag => query.PageIds.Contains(tag.NodeId) && db.AccessToNode(query.UserId, tag.NodeId) != AccessLevel.None)
            .OrderBy(tag => tag.Tag.Key)
            .Select(tag => new { tag.NodeId, Tag = new TagSummary(tag.TagId, tag.Tag.Name) })
            .ToListAsync(cancellationToken)).ToLookup(tag => tag.NodeId, tag => tag.Tag);
}
