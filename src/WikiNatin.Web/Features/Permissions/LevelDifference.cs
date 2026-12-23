using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

// Writes what changed in levels for the audit log, such as "IT: View → Edit". The levels are by id, of a role or a space.
public static class LevelDifference
{
    public static IEnumerable<string> Describe(
        IReadOnlyDictionary<long, AccessLevel> before,
        IReadOnlyDictionary<long, AccessLevel> after,
        IReadOnlyDictionary<long, string> names) =>
        from id in before.Keys.Union(after.Keys)
        let old = before.GetValueOrDefault(id)
        let now = after.GetValueOrDefault(id)
        where old != now
        let name = names.GetValueOrDefault(id, "")
        orderby name
        select $"{name}: {old} → {now}";
}
