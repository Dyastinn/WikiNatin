using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;

namespace WikiNatin.Web.Infrastructure;

// Refuses passwords that attackers try first: the list in common-passwords.txt, and the user's own email or name.
// Identity calls this for every new password.
public class CommonPasswordCheck : IPasswordValidator<User>
{
    public const string ErrorCode = "CommonPassword";

    private static readonly Lazy<HashSet<string>> Common = new(ReadList);

    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user, string? password)
    {
        var text = (password ?? "").Trim();
        var isCommon = Common.Value.Contains(text)
            || text.Distinct().Count() < 4 // "aaaaaaaaaaaa"
            || text.Equals(user.Email, StringComparison.OrdinalIgnoreCase)
            || text.Equals(user.Name, StringComparison.OrdinalIgnoreCase);
        return Task.FromResult(isCommon
            ? IdentityResult.Failed(new IdentityError { Code = ErrorCode })
            : IdentityResult.Success);
    }

    private static HashSet<string> ReadList()
    {
        var assembly = typeof(CommonPasswordCheck).Assembly;
        var name = assembly.GetManifestResourceNames().Single(name => name.EndsWith("common-passwords.txt", StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
