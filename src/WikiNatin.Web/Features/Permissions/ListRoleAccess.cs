using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Permissions;

public record ListRoleAccessQuery(long RoleId, int Page);

// SpaceName is null for a space itself.
public record RoleAccess(long? SpaceId, long? NodeId, string Name, string? SpaceName, NodeKind? Kind, AccessLevel Level);

public class ListRoleAccessHandler(WikiDbContext db)
{
    // Every place where the role was given access. Leaves out what is deleted.
    public Task<PagedList<RoleAccess>> HandleAsync(ListRoleAccessQuery query, CancellationToken cancellationToken) =>
        db.Grants
            .Where(grant => grant.RoleId == query.RoleId)
            .SelectMany(
                grant => db.Spaces.Where(space => space.Id == grant.SpaceId).DefaultIfEmpty(),
                (grant, space) => new { grant, space })
            .SelectMany(
                item => db.Nodes.Where(node => node.Id == item.grant.NodeId).DefaultIfEmpty(),
                (item, node) => new { item.grant, item.space, node })
            .Where(item => item.space != null || item.node != null)
            .OrderBy(item => item.space != null ? item.space.Name : item.node!.Space.Name)
            .ThenBy(item => item.node != null)
            .ThenBy(item => item.node!.Title)
            .ThenBy(item => item.grant.Id)
            .Select(item => new RoleAccess(
                item.grant.SpaceId,
                item.grant.NodeId,
                item.space != null ? item.space.Name : item.node!.Title,
                item.node != null ? item.node.Space.Name : null,
                item.node != null ? item.node.Kind : null,
                item.grant.Level))
            .ToPagedListAsync(query.Page, cancellationToken);
}
