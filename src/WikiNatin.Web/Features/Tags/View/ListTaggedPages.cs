using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Tags;

// Page is the page of the list, from 1.
public record ListTaggedPagesQuery(long TagId, long UserId, int Page);

public record TaggedPage(long Id, string Title, bool IsPrivate, long SpaceId, string SpaceName);

public class ListTaggedPagesHandler(WikiDbContext db)
{
    public const int PageSize = 50;

    // Only what the user can view, also in the count. The pages of a space follow each other.
    public Task<CountedList<TaggedPage>> HandleAsync(ListTaggedPagesQuery query, CancellationToken cancellationToken) =>
        db.PageTags
            .Where(tag => tag.TagId == query.TagId)
            .Join(db.AccessInSpaces(query.UserId, null), tag => tag.NodeId, visible => visible.NodeId, (tag, _) => tag.Node)
            .OrderBy(page => page.Space.Name)
            .ThenBy(page => page.SpaceId)
            .ThenBy(page => page.Title)
            .ThenBy(page => page.Id)
            .Select(page => new TaggedPage(page.Id, page.Title, page.IsPrivate, page.SpaceId, page.Space.Name))
            .ToCountedListAsync(query.Page, PageSize, cancellationToken);
}
