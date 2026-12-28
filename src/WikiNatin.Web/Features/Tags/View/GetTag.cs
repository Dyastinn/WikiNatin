using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Tags;

public record GetTagQuery(long Id, long UserId);

public class GetTagHandler(WikiDbContext db)
{
    // Null when no page the user can view has it, as if there were no such tag.
    public Task<TagSummary?> HandleAsync(GetTagQuery query, CancellationToken cancellationToken) =>
        db.PageTags
            .Where(tag => tag.TagId == query.Id)
            .Join(db.AccessInSpaces(query.UserId, null), tag => tag.NodeId, visible => visible.NodeId, (tag, _) => tag.Tag)
            .Select(tag => new TagSummary(tag.Id, tag.Name))
            .FirstOrDefaultAsync(cancellationToken);
}
