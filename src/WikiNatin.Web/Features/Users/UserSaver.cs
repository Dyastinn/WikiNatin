using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace WikiNatin.Web.Features.Users;

public static class UserSaver
{
    // Identity looks whether the email is free, and then saves. When someone else takes it in between,
    // the unique index in the database refuses the second one.
    public static async Task<SaveUserResult> SaveAsync(Func<Task<IdentityResult>> save)
    {
        try
        {
            var result = await save();
            if (result.Succeeded)
            {
                return SaveUserResult.Saved;
            }

            var codes = result.Errors.Select(error => error.Code).ToList();
            return codes.Contains(nameof(IdentityErrorDescriber.DuplicateEmail))
                ? SaveUserResult.EmailTaken
                : throw new InvalidOperationException(string.Join(", ", codes)); // The form has the same rules.
        }
        catch (DbUpdateException error)
            when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return SaveUserResult.EmailTaken;
        }
    }
}
