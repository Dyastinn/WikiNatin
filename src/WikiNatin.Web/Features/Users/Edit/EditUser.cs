using System.Globalization;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Users;

public record EditUserCommand(long Id, string Name, string Email);

public class EditUserHandler(UserManager<User> users, ILogger<EditUserHandler> logger)
{
    public async Task<SaveUserResult> HandleAsync(EditUserCommand command)
    {
        var user = await users.FindByIdAsync(command.Id.ToString(CultureInfo.InvariantCulture));
        if (user is null)
        {
            return SaveUserResult.NotFound;
        }

        user.Name = command.Name.Trim();
        user.Email = user.UserName = command.Email.Trim();
        var result = await UserSaver.SaveAsync(() => users.UpdateAsync(user));
        if (result == SaveUserResult.Saved)
        {
            logger.LogInformation("User {UserId} was changed.", user.Id);
        }

        return result;
    }
}
