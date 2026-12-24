using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// Without a section, what is at the top level of the space.
public record ListChildrenQuery(long SpaceId, long? SectionId, long UserId, int Page);

// A page has the start of its text and its last save. A section has the number of items directly in it that the user can view.
public record ChildSummary(
    long Id, NodeKind Kind, string Title, bool IsPrivate, AccessLevel Level, string? Preview, DateTimeOffset? UpdatedAt, int ItemCount);

public class ListChildrenHandler(WikiDbContext db)
{
    private const int PreviewLength = 160;

    // Only direct children the user can view, in the order people gave them.
    public Task<PagedList<ChildSummary>> HandleAsync(ListChildrenQuery query, CancellationToken cancellationToken)
    {
        var visible = db.AccessInSpaces(query.UserId, query.SpaceId).Select(access => access.NodeId);
        return db.Nodes
            .Where(node => node.SpaceId == query.SpaceId && node.ParentId == query.SectionId && visible.Contains(node.Id))
            .OrderBy(node => node.Position)
            .ThenBy(node => node.Id)
            .Select(node => new ChildSummary(
                node.Id,
                node.Kind,
                node.Title,
                node.IsPrivate,
                db.AccessToNode(query.UserId, node.Id),
                node.Revisions
                    .OrderByDescending(revision => revision.Number)
                    .Select(revision => revision.PlainText.Length > PreviewLength
                        ? revision.PlainText.Substring(0, PreviewLength) + "…"
                        : revision.PlainText)
                    .FirstOrDefault(),
                node.Revisions
                    .OrderByDescending(revision => revision.Number)
                    .Select(revision => (DateTimeOffset?)revision.CreatedAt)
                    .FirstOrDefault(),
                node.Kind == NodeKind.Section
                    ? db.Nodes.Count(
                        child => child.SpaceId == node.SpaceId && child.ParentId == node.Id && visible.Contains(child.Id))
                    : 0))
            .ToPagedListAsync(query.Page, cancellationToken);
    }
}
