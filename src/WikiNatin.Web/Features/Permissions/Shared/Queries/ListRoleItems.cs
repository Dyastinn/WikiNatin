using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Permissions;

public record ListRoleItemsQuery(long RoleId, int Page);

public record RoleItem(long Id, string Name, string SpaceName, NodeKind Kind, AccessLevel Level);

public class ListRoleItemsHandler(WikiDbContext db)
{
    // The sections and pages the role was added to. Leaves out what is deleted. Checks nothing, and names private items
    // too: the page of a role only shows it to an Admin.
    public Task<PagedList<RoleItem>> HandleAsync(ListRoleItemsQuery query, CancellationToken cancellationToken) =>
        db.Grants
            .Where(grant => grant.RoleId == query.RoleId)
            .Join(db.Nodes, grant => grant.NodeId, node => node.Id, (grant, node) => new { grant.Level, node })
            .OrderBy(item => item.node.Space.Name)
            .ThenBy(item => item.node.Title)
            .ThenBy(item => item.node.Id)
            .Select(item => new RoleItem(
                item.node.Id, item.node.Title, item.node.Space.Name, item.node.Kind, item.Level))
            .ToPagedListAsync(query.Page, cancellationToken);
}
