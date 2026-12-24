using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace WikiNatin.Web.Infrastructure;

public static class IdentitySaver
{
    // False when the email or name is taken; duplicateCode is what Identity calls that. Identity looks first and then
    // saves. When someone else takes it in between, the unique index in the database refuses the second one.
    public static async Task<bool> SaveAsync(Func<Task<IdentityResult>> save, string duplicateCode)
    {
        try
        {
            var result = await save();
            if (result.Succeeded)
            {
                return true;
            }

            var codes = result.Errors.Select(error => error.Code).ToList();
            return codes.Contains(duplicateCode)
                ? false
                : throw new InvalidOperationException(string.Join(", ", codes)); // The form has the same rules.
        }
        catch (DbUpdateException error)
            when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }
}
