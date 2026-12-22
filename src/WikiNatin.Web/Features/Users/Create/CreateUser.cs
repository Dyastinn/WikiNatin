using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Users;

public record CreateUserCommand(string Name, string Email);

// The password is only known here. The database has its hash.
public record CreatedUser(SaveUserResult Result, long Id = 0, string TemporaryPassword = "");

public class CreateUserHandler(UserManager<User> users, ILogger<CreateUserHandler> logger)
{
    public async Task<CreatedUser> HandleAsync(CreateUserCommand command)
    {
        var email = command.Email.Trim();
        var user = new User { Name = command.Name.Trim(), Email = email, UserName = email, MustChangePassword = true };
        var password = TemporaryPassword.Create();
        var result = await UserSaver.SaveAsync(() => users.CreateAsync(user, password));
        if (result != SaveUserResult.Saved)
        {
            return new CreatedUser(result);
        }

        logger.LogInformation("User {UserId} was created.", user.Id);
        return new CreatedUser(result, user.Id, password);
    }
}
