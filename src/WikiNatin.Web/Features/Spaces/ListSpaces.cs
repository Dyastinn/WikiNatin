using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Spaces;

public record ListSpacesQuery(int Page);

// UpdatedAt is the newest save of a page in the space. Null when it has no pages.
public record SpaceCard(long Id, string Name, string Slug, string? Description, DateTimeOffset? UpdatedAt)
{
    // The cover color, 1 to 8 (components.css). It comes from the id, so a space always keeps its color.
    public long Color => Id % 8 + 1;
}

public class ListSpacesHandler(WikiDbContext db)
{
    public Task<PagedList<SpaceCard>> HandleAsync(ListSpacesQuery query, CancellationToken cancellationToken) =>
        db.Spaces
            .OrderBy(space => space.Name)
            .ThenBy(space => space.Id)
            .Select(space => new SpaceCard(
                space.Id,
                space.Name,
                space.Slug,
                space.Description,
                db.PageRevisions
                    .Where(revision => revision.Node.SpaceId == space.Id)
                    .Max(revision => (DateTimeOffset?)revision.CreatedAt)))
            .ToPagedListAsync(query.Page, cancellationToken);
}
