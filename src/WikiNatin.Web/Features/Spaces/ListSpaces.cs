using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Spaces;

public record ListSpacesQuery(int Page);

public record SpaceSummary(long Id, string Name, string Slug, string? Description);

public class ListSpacesHandler(WikiDbContext db)
{
    public Task<PagedList<SpaceSummary>> HandleAsync(ListSpacesQuery query, CancellationToken cancellationToken) =>
        db.Spaces
            .OrderBy(space => space.Name)
            .ThenBy(space => space.Id)
            .Select(space => new SpaceSummary(space.Id, space.Name, space.Slug, space.Description))
            .ToPagedListAsync(query.Page, cancellationToken);
}
