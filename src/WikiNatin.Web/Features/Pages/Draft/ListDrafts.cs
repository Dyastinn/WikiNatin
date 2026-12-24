using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Pages;

public record ListDraftsQuery(long UserId, int Page);

// Title can be empty for a new page. Above are the names of the space and sections it is in, from the top down.
public record DraftSummary(DraftPlace Place, string Title, IReadOnlyList<string> Above, DateTimeOffset UpdatedAt);

public class ListDraftsHandler(WikiDbContext db, ListAboveHandler listAbove)
{
    // Few, because Home has more lists.
    private const int PageSize = 5;

    // Only the user's own, the newest first. Leaves out a draft in a place the user can't edit anymore, because the form
    // doesn't open there. It comes back when they can.
    public async Task<PagedList<DraftSummary>> HandleAsync(ListDraftsQuery query, CancellationToken cancellationToken)
    {
        var editable = db.AccessInSpaces(query.UserId, null)
            .Where(access => access.Level >= AccessLevel.Edit)
            .Select(access => access.NodeId);
        var drafts = await db.PageDrafts
            .Where(draft => draft.UserId == query.UserId
                && (draft.PageId != null
                    ? editable.Contains(draft.PageId.Value)
                    : draft.SectionId != null
                        ? editable.Contains(draft.SectionId.Value)
                            && db.Nodes.Any(section => section.Id == draft.SectionId && section.SpaceId == draft.SpaceId)
                        : db.AccessToSpace(query.UserId, draft.SpaceId!.Value) >= AccessLevel.Edit))
            .OrderByDescending(draft => draft.UpdatedAt)
            .ThenByDescending(draft => draft.Id)
            .Select(draft => new
            {
                draft.PageId,
                draft.SpaceId,
                draft.SectionId,
                draft.Title,
                draft.UpdatedAt,

                // The page, or the section of a new one. A new page at the top of a space has only the space.
                Item = db.Nodes
                    .Where(node => node.Id == (draft.PageId ?? draft.SectionId))
                    .Select(node => new { node.Title, Space = node.Space.Name })
                    .FirstOrDefault(),
                Space = db.Spaces.Where(space => space.Id == draft.SpaceId).Select(space => space.Name).FirstOrDefault(),
            })
            .ToPagedListAsync(query.Page, cancellationToken, PageSize);
        var above = await listAbove.HandleAsync(
            new ListAboveQuery([.. drafts.Items.Select(draft => draft.PageId ?? draft.SectionId).OfType<long>()]), cancellationToken);
        return new PagedList<DraftSummary>(
            [.. drafts.Items.Select(draft => draft.PageId is not null
                ? new DraftSummary(
                    DraftPlace.ForPage(draft.PageId.Value),
                    draft.Title.Length == 0 ? draft.Item!.Title : draft.Title,
                    [draft.Item!.Space, .. above[draft.PageId.Value]],
                    draft.UpdatedAt)
                : new DraftSummary(
                    DraftPlace.ForNewPage(draft.SpaceId!.Value, draft.SectionId),
                    draft.Title,
                    draft.SectionId is null ? [draft.Space!] : [draft.Space!, .. above[draft.SectionId.Value], draft.Item!.Title],
                    draft.UpdatedAt))],
            drafts.Page,
            drafts.HasMore);
    }
}
