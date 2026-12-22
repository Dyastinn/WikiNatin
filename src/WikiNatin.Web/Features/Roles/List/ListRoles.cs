using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Roles;

public record ListRolesQuery(int Page);

public class ListRolesHandler(WikiDbContext db)
{
    public Task<PagedList<RoleDetails>> HandleAsync(ListRolesQuery query, CancellationToken cancellationToken) =>
        db.Roles
            .OrderBy(role => role.Name)
            .ThenBy(role => role.Id)
            .Select(RoleDetails.From(db))
            .ToPagedListAsync(query.Page, cancellationToken);
}
