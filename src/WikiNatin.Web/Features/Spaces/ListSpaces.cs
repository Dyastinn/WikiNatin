using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Spaces;

public record ListSpacesQuery(int Page);

public record SpaceSummary(long Id, string Name, string Slug, string? Description);

public record SpaceList(IReadOnlyList<SpaceSummary> Spaces, bool HasMore);

public class ListSpacesHandler(WikiDbContext db)
{
    public const int PageSize = 50;

    public async Task<SpaceList> HandleAsync(ListSpacesQuery query, CancellationToken cancellationToken)
    {
        // One extra row tells whether there is a next page.
        var spaces = await db.Spaces
            .OrderBy(space => space.Name)
            .ThenBy(space => space.Id)
            .Skip((query.Page - 1) * PageSize)
            .Take(PageSize + 1)
            .Select(space => new SpaceSummary(space.Id, space.Name, space.Slug, space.Description))
            .ToListAsync(cancellationToken);

        return new SpaceList(spaces.Take(PageSize).ToList(), spaces.Count > PageSize);
    }
}
