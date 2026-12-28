using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

public record GetUserQuery(long Id);

public record UserDetails(
    long Id, string Name, string Email, long? PictureId, bool IsDisabled, IReadOnlyList<long> RoleIds, bool IsProtected,
    bool HasCompanyLogin, string? WindowsAccount)
{
    // For what a page shows. The handlers check it again with CanChangeUserAsync.
    public bool CanBeChangedBy(ClaimsPrincipal user) => user.IsAdmin() || !IsProtected;
}

public class GetUserHandler(WikiDbContext db)
{
    // Null when there is no such user.
    public Task<UserDetails?> HandleAsync(GetUserQuery query, CancellationToken cancellationToken)
    {
        var onlyForAdmin = db.ProtectedUserIds();
        return db.Users
            .Where(user => user.Id == query.Id)
            .Select(user => new UserDetails(
                user.Id, user.Name, user.Email!, user.PictureId, user.DisabledAt != null,
                db.UserRoles.Where(member => member.UserId == user.Id).Select(member => member.RoleId).ToList(),
                onlyForAdmin.Contains(user.Id),
                db.UserLogins.Any(login => login.UserId == user.Id && login.LoginProvider != WindowsLogin.Provider),
                db.UserLogins
                    .Where(login => login.UserId == user.Id && login.LoginProvider == WindowsLogin.Provider)
                    .Select(login => login.ProviderDisplayName)
                    .SingleOrDefault()))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
