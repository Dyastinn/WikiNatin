using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Roles;

public record DeleteRoleCommand(long Id, long ActorId);

public enum DeleteRoleResult
{
    Deleted,

    // Also for Admin, which is built in.
    NotFound,

    // Only Admin can delete this role.
    Refused,
}

public class DeleteRoleHandler(
    WikiDbContext db,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<DeleteRoleHandler> logger)
{
    // Really deletes it, and with it who had it. The users stay.
    public async Task<DeleteRoleResult> HandleAsync(DeleteRoleCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockAdminsAsync(cancellationToken);
        var roles = db.Roles.Where(role => role.Id == command.Id && role.Name != Role.Admin);
        var name = await roles.Select(role => role.Name).SingleOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return DeleteRoleResult.NotFound;
        }

        if (!await db.CanChangeRoleAsync(command.ActorId, command.Id, cancellationToken))
        {
            return DeleteRoleResult.Refused;
        }

        var people = await db.UserRoles.CountAsync(member => member.RoleId == command.Id, cancellationToken);
        await roles.ExecuteDeleteAsync(cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.ActorId, AuditAction.RoleDeleted, name, text["Audit.PeopleCount", people]), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Role {RoleId} was deleted by user {ActorId}.", command.Id, command.ActorId);
        return DeleteRoleResult.Deleted;
    }
}
