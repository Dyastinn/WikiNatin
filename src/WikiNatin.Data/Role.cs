using Microsoft.AspNetCore.Identity;

namespace WikiNatin.Data;

public class Role : IdentityRole<long>
{
    // Skips every permission check (D1).
    public const string Admin = "Admin";
}
