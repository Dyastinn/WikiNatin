using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Tags;

public record SuggestTagsQuery(long UserId, string? Text);

public class SuggestTagsHandler(WikiDbContext db)
{
    private const int Max = 8;

    // Tags with these words in them, from pages the user can view. First the ones that begin with the text, then the ones
    // on most of those pages.
    public async Task<IReadOnlyList<string>> HandleAsync(SuggestTagsQuery query, CancellationToken cancellationToken)
    {
        var patterns = LikePatterns.From(query.Text);
        if (patterns.Count == 0)
        {
            return [];
        }

        var start = patterns[0][1..]; // Without the % in front.
        return await db.PageTags
            .Join(db.AccessInSpaces(query.UserId, null), tag => tag.NodeId, visible => visible.NodeId, (tag, _) => tag.Tag)
            .Where(tag => patterns.All(pattern => EF.Functions.ILike(tag.Name, pattern, LikePatterns.Escape)))
            .GroupBy(tag => new { tag.Name, tag.Key })
            .OrderByDescending(tag => EF.Functions.ILike(tag.Key.Name, start, LikePatterns.Escape))
            .ThenByDescending(tag => tag.Count())
            .ThenBy(tag => tag.Key.Key)
            .Select(tag => tag.Key.Name)
            .Take(Max)
            .ToListAsync(cancellationToken);
    }
}
