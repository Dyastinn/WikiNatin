using Microsoft.EntityFrameworkCore;

namespace WikiNatin.Data;

// Keeps at least one Admin who can sign in, and keeps people who manage users from making themselves Admin (D16).
public static class Admins
{
    // Only one change at a time to who is Admin, and to what roles allow. Without it, two Admins could disable each
    // other at the same moment. Call this inside a transaction, before looking who is Admin.
    public static Task LockAdminsAsync(this WikiDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM roles WHERE name = {Role.Admin} FOR UPDATE", cancellationToken);

    public static Task<bool> HasOtherAdminAsync(this WikiDbContext db, long userId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(
            user => user.Id != userId
                && user.DisabledAt == null
                && db.UserRoles.Any(member => member.UserId == user.Id
                    && db.Roles.Any(role => role.Id == member.RoleId && role.Name == Role.Admin)),
            cancellationToken);

    public static Task<bool> IsAdminAsync(this WikiDbContext db, long userId, CancellationToken cancellationToken) =>
        db.UserRoles.AnyAsync(
            member => member.UserId == userId
                && db.Roles.Any(role => role.Id == member.RoleId && role.Name == Role.Admin),
            cancellationToken);

    public static Task<bool> CanCreateSpacesAsync(this WikiDbContext db, long userId, CancellationToken cancellationToken) =>
        db.UserRoles.AnyAsync(
            member => member.UserId == userId
                && db.Roles.Any(role => role.Id == member.RoleId && (role.Name == Role.Admin || role.CanCreateSpaces)),
            cancellationToken);

    // The roles that only Admin can change or give to someone.
    public static IQueryable<long> ProtectedRoleIds(this WikiDbContext db) =>
        db.Roles.Where(role => role.Name == Role.Admin || role.CanManageUsers).Select(role => role.Id);

    // The users that only Admin can change.
    public static IQueryable<long> ProtectedUserIds(this WikiDbContext db)
    {
        var roles = db.ProtectedRoleIds();
        return db.UserRoles.Where(member => roles.Contains(member.RoleId)).Select(member => member.UserId);
    }

    public static async Task<bool> CanChangeRoleAsync(
        this WikiDbContext db, long actorId, long roleId, CancellationToken cancellationToken) =>
        !await db.ProtectedRoleIds().ContainsAsync(roleId, cancellationToken)
            || await db.IsAdminAsync(actorId, cancellationToken);

    public static async Task<bool> CanChangeUserAsync(
        this WikiDbContext db, long actorId, long userId, CancellationToken cancellationToken) =>
        !await db.ProtectedUserIds().ContainsAsync(userId, cancellationToken)
            || await db.IsAdminAsync(actorId, cancellationToken);
}
