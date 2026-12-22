using Microsoft.AspNetCore.Identity;

namespace WikiNatin.Data;

// A person who can sign in with their email. Identity adds the email, the hashed password and the lockout.
// UserName is always the same as the email.
public class User : IdentityUser<long>
{
    // Shown to others.
    public required string Name { get; set; }

    // The password came from an Admin or the server, so the user has to choose their own first.
    public bool MustChangePassword { get; set; }

    // A disabled user can't sign in. Users are never deleted, because pages say who wrote them.
    public DateTimeOffset? DisabledAt { get; set; }
}
