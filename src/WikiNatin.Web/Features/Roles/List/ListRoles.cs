using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Roles;

public record ListRolesQuery(string? Words, int Page, int Size);

public class ListRolesHandler(WikiDbContext db)
{
    public Task<CountedList<RoleDetails>> HandleAsync(ListRolesQuery query, CancellationToken cancellationToken)
    {
        var roles = db.Roles.AsQueryable();
        foreach (var word in SearchWords.ToPatterns(query.Words))
        {
            roles = roles.Where(role => EF.Functions.ILike(role.Name!, word, SearchWords.Escape)
                || EF.Functions.ILike(role.Description!, word, SearchWords.Escape));
        }

        return roles
            .OrderBy(role => role.Name)
            .ThenBy(role => role.Id)
            .Select(RoleDetails.From(db))
            .ToCountedListAsync(query.Page, query.Size, cancellationToken);
    }
}
