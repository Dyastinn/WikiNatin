using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Export;

// What every export reads: only what the user can view, and only the newest text.
public class ExportReader(WikiDbContext db)
{
    public async Task<IReadOnlyList<ExportEntry>> ListAsync(
        long userId, long spaceId, long? start, string ending, CancellationToken cancellationToken)
    {
        var visible = db.AccessInSpaces(userId, spaceId).Select(access => access.NodeId);
        var items = await db.Nodes
            .Where(node => node.SpaceId == spaceId && visible.Contains(node.Id))
            .OrderBy(node => node.Position)
            .ThenBy(node => node.Id)
            .Select(node => new ExportItem(node.Id, node.ParentId, node.Kind, node.Title))
            .ToListAsync(cancellationToken);
        return ExportTree.Create(items, start, ending);
    }

    // By page. A page without a saved text isn't in it.
    public Task<Dictionary<long, string>> ReadTextsAsync(IEnumerable<ExportEntry> pages, CancellationToken cancellationToken)
    {
        var ids = pages.Select(page => page.Item.Id).ToArray();
        return db.PageRevisions
            .Where(revision => ids.Contains(revision.NodeId)
                && !db.PageRevisions.Any(newer => newer.NodeId == revision.NodeId && newer.Number > revision.Number))
            .Select(revision => new { revision.NodeId, revision.Html })
            .ToDictionaryAsync(revision => revision.NodeId, revision => revision.Html, cancellationToken);
    }
}
