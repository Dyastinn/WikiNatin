using Microsoft.AspNetCore.Mvc.ModelBinding;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Roles;

// What a role can open, and what else it can do.
public class RoleAccessForm
{
    [BindRequired]
    public AccessLevel AllSpaces { get; set; }

    public List<LevelChoice> Spaces { get; set; } = [];

    // Browsers leave out a checkbox that isn't checked.
    public bool CanCreateSpaces { get; set; }

    public bool CanManageUsers { get; set; }
}
