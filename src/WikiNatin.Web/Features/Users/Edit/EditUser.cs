using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Roles;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

public record EditUserCommand(
    long Id, string Name, string Email, IReadOnlyCollection<long> RoleIds, long ActorId, bool RemovePicture = false);

public enum EditUserResult
{
    Saved,
    NotFound,
    EmailTaken,

    // Without the Admin role on this user, nobody could manage the wiki.
    LastAdmin,

    // Only Admin can change this user, or give one of these roles.
    Refused,
}

public class EditUserHandler(
    WikiDbContext db,
    UserManager<User> users,
    SetUserRolesHandler setUserRoles,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<EditUserHandler> logger)
{
    public async Task<EditUserResult> HandleAsync(EditUserCommand command, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(command.Id.ToString(CultureInfo.InvariantCulture));
        if (user is null)
        {
            return EditUserResult.NotFound;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (nameBefore, emailBefore) = (user.Name, user.Email);
        user.Name = command.Name.Trim();
        user.Email = user.UserName = command.Email.Trim();
        var losesPicture = command.RemovePicture && user.PictureId is not null;
        if (losesPicture)
        {
            user.PictureId = null;
        }

        if (!await IdentitySaver.SaveAsync(
            () => users.UpdateAsync(user), nameof(IdentityErrorDescriber.DuplicateEmail)))
        {
            return EditUserResult.EmailTaken;
        }

        string[] changes =
        [
            .. nameBefore == user.Name ? Array.Empty<string>() : [text["Audit.Change", text["Audit.Name"], nameBefore, user.Name]],
            .. emailBefore == user.Email ? Array.Empty<string>() : [text["Audit.EmailChanged"]],
            .. losesPicture ? [text["Audit.PictureRemoved"]] : Array.Empty<string>(),
        ];
        if (changes.Length > 0)
        {
            await recordAudit.HandleAsync(
                new RecordAuditCommand(command.ActorId, AuditAction.UserChanged, user.Name, string.Join(", ", changes)),
                cancellationToken);
        }

        var setRoles = new SetUserRolesCommand(user.Id, command.RoleIds, command.ActorId);
        switch (await setUserRoles.HandleAsync(setRoles, cancellationToken))
        {
            case SetUserRolesResult.LastAdmin:
                return EditUserResult.LastAdmin;

            case SetUserRolesResult.Refused:
                return EditUserResult.Refused;
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} was changed by user {ActorId}.", user.Id, command.ActorId);
        return EditUserResult.Saved;
    }
}
