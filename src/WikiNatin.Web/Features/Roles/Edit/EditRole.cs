using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Roles;

public record EditRoleCommand(long Id, string Name, string? Description, long ActorId);

public enum EditRoleResult
{
    Saved,

    // Also for Admin, which is built in.
    NotFound,
    NameTaken,

    // Only Admin can change this role.
    Refused,
}

public class EditRoleHandler(
    WikiDbContext db,
    RoleManager<Role> roles,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<EditRoleHandler> logger)
{
    public async Task<EditRoleResult> HandleAsync(EditRoleCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockAdminsAsync(cancellationToken);
        var role = await roles.FindByIdAsync(command.Id.ToString(CultureInfo.InvariantCulture));
        if (role is null || role.Name == Role.Admin)
        {
            return EditRoleResult.NotFound;
        }

        if (!await db.CanChangeRoleAsync(command.ActorId, command.Id, cancellationToken))
        {
            return EditRoleResult.Refused;
        }

        var before = role.Name;
        role.Name = command.Name.Trim();
        role.Description = RoleForm.Clean(command.Description);
        if (!await IdentitySaver.SaveAsync(
            () => roles.UpdateAsync(role), nameof(IdentityErrorDescriber.DuplicateRoleName)))
        {
            return EditRoleResult.NameTaken;
        }

        await recordAudit.HandleAsync(
            new RecordAuditCommand(
                command.ActorId, AuditAction.RoleChanged, role.Name,
                before == role.Name ? "" : text["Audit.Change", text["Audit.Name"], before!, role.Name]),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Role {RoleId} was changed by user {ActorId}.", role.Id, command.ActorId);
        return EditRoleResult.Saved;
    }
}
