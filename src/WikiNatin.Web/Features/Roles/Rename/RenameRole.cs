using System.Globalization;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Roles;

public record RenameRoleCommand(long Id, string Name);

public enum RenameRoleResult
{
    Saved,

    // Also for Admin, which is built in.
    NotFound,
    NameTaken,
}

public class RenameRoleHandler(RoleManager<Role> roles, ILogger<RenameRoleHandler> logger)
{
    public async Task<RenameRoleResult> HandleAsync(RenameRoleCommand command)
    {
        var role = await roles.FindByIdAsync(command.Id.ToString(CultureInfo.InvariantCulture));
        if (role is null || role.Name == Role.Admin)
        {
            return RenameRoleResult.NotFound;
        }

        role.Name = command.Name.Trim();
        if (!await IdentitySaver.SaveAsync(
            () => roles.UpdateAsync(role), nameof(IdentityErrorDescriber.DuplicateRoleName)))
        {
            return RenameRoleResult.NameTaken;
        }

        logger.LogInformation("Role {RoleId} was renamed.", role.Id);
        return RenameRoleResult.Saved;
    }
}
