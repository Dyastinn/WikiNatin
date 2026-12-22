using Microsoft.AspNetCore.Identity;

namespace WikiNatin.Data;

public class Role : IdentityRole<long>
{
    // Skips every permission check (D1).
    public const string Admin = "Admin";

    public string? Description { get; set; }

    // In every space, also ones that are made later. Like a grant on each of them.
    public AccessLevel AllSpacesLevel { get; set; }

    public bool CanCreateSpaces { get; set; }

    // Everyone in it can manage users and roles. Only Admin can change such a role, and who is in it (D16).
    public bool CanManageUsers { get; set; }
}
