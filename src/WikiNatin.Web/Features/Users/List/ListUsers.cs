using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Users;

public record ListUsersQuery(string? Words, int Page, int Size);

public record UserSummary(
    long Id, string Name, long? PictureId, string Email, bool IsAdmin, bool IsProtected, bool IsDisabled);

public class ListUsersHandler(WikiDbContext db)
{
    public Task<CountedList<UserSummary>> HandleAsync(ListUsersQuery query, CancellationToken cancellationToken)
    {
        var onlyForAdmin = db.ProtectedUserIds();
        var users = db.Users.AsQueryable();
        foreach (var word in SearchWords.ToPatterns(query.Words))
        {
            users = users.Where(user => EF.Functions.ILike(user.Name, word, SearchWords.Escape)
                || EF.Functions.ILike(user.Email!, word, SearchWords.Escape));
        }

        return users
            .OrderBy(user => user.Name)
            .ThenBy(user => user.Id)
            .Select(user => new UserSummary(
                user.Id,
                user.Name,
                user.PictureId,
                user.Email!,
                db.UserRoles.Any(member => member.UserId == user.Id
                    && db.Roles.Any(role => role.Id == member.RoleId && role.Name == Role.Admin)),
                onlyForAdmin.Contains(user.Id),
                user.DisabledAt != null))
            .ToCountedListAsync(query.Page, query.Size, cancellationToken);
    }
}
