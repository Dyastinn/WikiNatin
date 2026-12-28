using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Roles;

public record ListOtherUsersQuery(long RoleId, string Words, bool IsAdmin);

// HasMore: others match too.
public record OtherUsers(IReadOnlyList<MemberSummary> Items, bool HasMore);

public class ListOtherUsersHandler(WikiDbContext db)
{
    private const int Limit = 10;

    // Who can be added to the role, found by a part of their name or email. Leaves out disabled users, and those that only
    // Admin can change.
    public async Task<OtherUsers> HandleAsync(
        ListOtherUsersQuery query, CancellationToken cancellationToken)
    {
        var onlyForAdmin = db.ProtectedUserIds();
        var users = db.Users
            .Where(user => user.DisabledAt == null
                && (query.IsAdmin || !onlyForAdmin.Contains(user.Id))
                && !db.UserRoles.Any(member => member.UserId == user.Id && member.RoleId == query.RoleId));
        foreach (var word in LikePatterns.From(query.Words))
        {
            users = users.Where(user => EF.Functions.ILike(user.Name, word, LikePatterns.Escape)
                || EF.Functions.ILike(user.Email!, word, LikePatterns.Escape));
        }

        // One extra row tells whether there are more.
        var found = await users
            .OrderBy(user => user.Name)
            .ThenBy(user => user.Id)
            .Take(Limit + 1)
            .Select(user => new MemberSummary(
                user.Id, user.Name, user.PictureId, user.Email!, onlyForAdmin.Contains(user.Id)))
            .ToListAsync(cancellationToken);
        return new OtherUsers([.. found.Take(Limit)], found.Count > Limit);
    }
}
