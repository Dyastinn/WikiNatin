using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Roles;

public record DeleteRoleCommand(long Id);

public class DeleteRoleHandler(WikiDbContext db, ILogger<DeleteRoleHandler> logger)
{
    // Really deletes it, and with it who had it. The users stay. False when there is no such role, or it is Admin.
    public async Task<bool> HandleAsync(DeleteRoleCommand command, CancellationToken cancellationToken)
    {
        var deleted = await db.Roles
            .Where(role => role.Id == command.Id && role.Name != Role.Admin)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
        {
            logger.LogInformation("Role {RoleId} was deleted.", command.Id);
        }

        return deleted > 0;
    }
}
