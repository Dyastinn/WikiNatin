using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Roles;

public record ListMembersQuery(long RoleId, int Page);

public record MemberSummary(long Id, string Name, long? PictureId, string Email, bool IsProtected);

public class ListMembersHandler(WikiDbContext db)
{
    public Task<PagedList<MemberSummary>> HandleAsync(ListMembersQuery query, CancellationToken cancellationToken)
    {
        var onlyForAdmin = db.ProtectedUserIds();
        return db.Users
            .Where(user => db.UserRoles.Any(member => member.UserId == user.Id && member.RoleId == query.RoleId))
            .OrderBy(user => user.Name)
            .ThenBy(user => user.Id)
            .Select(user => new MemberSummary(
                user.Id, user.Name, user.PictureId, user.Email!, onlyForAdmin.Contains(user.Id)))
            .ToPagedListAsync(query.Page, cancellationToken);
    }
}
