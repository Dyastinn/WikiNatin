using Microsoft.EntityFrameworkCore;

namespace WikiNatin.Data;

// Keeps at least one Admin who can sign in.
public static class Admins
{
    // Only one change at a time to who is Admin. Without it, two Admins could disable each other at the same moment.
    // Call this inside a transaction, before looking who is Admin.
    public static Task LockAdminsAsync(this WikiDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM roles WHERE name = {Role.Admin} FOR UPDATE", cancellationToken);

    public static Task<bool> HasOtherAdminAsync(this WikiDbContext db, long userId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(
            user => user.Id != userId
                && user.DisabledAt == null
                && db.UserRoles.Any(member => member.UserId == user.Id
                    && db.Roles.Any(role => role.Id == member.RoleId && role.Name == Role.Admin)),
            cancellationToken);
}
