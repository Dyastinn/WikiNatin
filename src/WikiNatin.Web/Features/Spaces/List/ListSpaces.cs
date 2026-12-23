using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Spaces;

public record ListSpacesQuery(long UserId, int Page);

// The newest save of a page. By is null when it is from before accounts.
public record LastSave(DateTimeOffset At, Person? By);

// LastSave is null when the space has no pages the user can view.
public record SpaceCard(long Id, string Name, string Slug, string? Description, long? PictureId, LastSave? LastSave)
{
    // Shown without a picture. The cover color, 1 to 8 (components.css). It comes from the id, so a space always keeps its color.
    public long Color => Id % 8 + 1;
}

public class ListSpacesHandler(WikiDbContext db)
{
    // Only the spaces the user can view.
    public Task<PagedList<SpaceCard>> HandleAsync(ListSpacesQuery query, CancellationToken cancellationToken)
    {
        var visible = db.AccessInSpaces(query.UserId, null).Select(access => access.NodeId);
        return db.Spaces
            .Where(space => db.AccessToSpace(query.UserId, space.Id) != AccessLevel.None)
            .OrderBy(space => space.Name)
            .ThenBy(space => space.Id)
            .Select(space => new SpaceCard(
                space.Id,
                space.Name,
                space.Slug,
                space.Description,
                space.PictureId,
                db.PageRevisions
                    .Where(revision => revision.Node.SpaceId == space.Id && visible.Contains(revision.NodeId))
                    .OrderByDescending(revision => revision.CreatedAt)
                    .ThenByDescending(revision => revision.Id)
                    .Select(revision => new LastSave(
                        revision.CreatedAt,
                        revision.Author == null ? null : new Person(revision.Author.Id, revision.Author.Name, revision.Author.PictureId)))
                    .FirstOrDefault()))
            .ToPagedListAsync(query.Page, cancellationToken);
    }
}
