using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Roles;

public record CreateRoleCommand(string Name, string? Description);

public class CreateRoleHandler(RoleManager<Role> roles, ILogger<CreateRoleHandler> logger)
{
    // The new id, or null when the name is taken. Capitals make no difference.
    public async Task<long?> HandleAsync(CreateRoleCommand command)
    {
        var role = new Role { Name = command.Name.Trim(), Description = RoleForm.Clean(command.Description) };
        if (!await IdentitySaver.SaveAsync(
            () => roles.CreateAsync(role), nameof(IdentityErrorDescriber.DuplicateRoleName)))
        {
            return null;
        }

        logger.LogInformation("Role {RoleId} was created.", role.Id);
        return role.Id;
    }
}
