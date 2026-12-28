using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Sections;

// Which roles can do more or less with an item once it is in Place. The user needs manage on both.
public record ListMoveChangesQuery(long UserId, long ItemId, AccessPlace Place);

public record AccessChange(long RoleId, string RoleName, int People, AccessLevel Before, AccessLevel After);

public record MoveChanges(IReadOnlyList<AccessChange> Roles)
{
    // Sent back with the form, so nobody confirms other changes than the ones they saw. Empty when nothing changes.
    public string Key => string.Join(' ', Roles.Select(role => $"{role.RoleId}:{(int)role.Before}-{(int)role.After}"));
}

public class ListMoveChangesHandler(GetPlaceHandler getPlace, ListAccessHandler listAccess)
{
    // Only what comes from above changes. What was given on the item itself moves along with it.
    public async Task<MoveChanges> HandleAsync(ListMoveChangesQuery query, CancellationToken cancellationToken)
    {
        var item = AccessPlace.ForNode(query.ItemId);
        if (await getPlace.HandleAsync(new GetPlaceQuery(query.UserId, item), cancellationToken) is not { IsPrivate: false })
        {
            return new MoveChanges([]);
        }

        // Without Admin, who has no sources and can always do everything.
        var before = (await listAccess.HandleAsync(new ListAccessQuery(query.UserId, item), cancellationToken))
            .Where(role => role.Sources.Count > 0)
            .ToDictionary(role => role.RoleId);
        var there = (await listAccess.HandleAsync(new ListAccessQuery(query.UserId, query.Place), cancellationToken))
            .Where(role => role.Sources.Count > 0)
            .ToDictionary(role => role.RoleId);
        return new MoveChanges([.. before.Values.UnionBy(there.Values, role => role.RoleId)
            .Select(role =>
            {
                var now = before.GetValueOrDefault(role.RoleId);
                var given = now?.Sources.Where(source => source.IsHere).Select(source => source.Level).DefaultIfEmpty().Max();
                var after = there.GetValueOrDefault(role.RoleId)?.Level;
                return new AccessChange(
                    role.RoleId,
                    role.RoleName,
                    role.People,
                    now?.Level ?? AccessLevel.None,
                    (AccessLevel)Math.Max((int)(given ?? AccessLevel.None), (int)(after ?? AccessLevel.None)));
            })
            .Where(role => role.Before != role.After)
            .OrderBy(role => role.After < role.Before)
            .ThenBy(role => role.RoleName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(role => role.RoleId)]);
    }
}
