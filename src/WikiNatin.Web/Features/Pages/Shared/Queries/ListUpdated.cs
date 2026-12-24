using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Pages;

public record ListUpdatedQuery(long UserId);

public class ListUpdatedHandler(WikiDbContext db, ListAboveHandler listAbove)
{
    private const int MaxShown = 8;

    // The new and changed pages, the last saved first. Only what the user can view.
    public async Task<IReadOnlyList<SharedItem>> HandleAsync(ListUpdatedQuery query, CancellationToken cancellationToken)
    {
        var visible = db.AccessInSpaces(query.UserId, null).Select(access => access.NodeId);
        var items = await db.PageRevisions
            .Where(revision => visible.Contains(revision.NodeId)
                && !db.PageRevisions.Any(newer => newer.NodeId == revision.NodeId && newer.Number > revision.Number))
            .OrderByDescending(revision => revision.CreatedAt)
            .ThenByDescending(revision => revision.Id)
            .Take(MaxShown)
            .Select(revision => new
            {
                revision.Node.Id,
                revision.Node.Kind,
                revision.Node.Title,
                revision.Node.IsPrivate,
                Space = revision.Node.Space.Name,
                LastEdit = new LastEdit(
                    revision.CreatedAt,
                    revision.Author == null ? null : new Person(revision.Author.Id, revision.Author.Name, revision.Author.PictureId)),
            })
            .ToListAsync(cancellationToken);
        var sections = await listAbove.HandleAsync(new ListAboveQuery([.. items.Select(item => item.Id)]), cancellationToken);
        return [.. items.Select(item => new SharedItem(
            item.Id, item.Kind, item.Title, item.IsPrivate, [item.Space, .. sections[item.Id]], item.LastEdit))];
    }
}
