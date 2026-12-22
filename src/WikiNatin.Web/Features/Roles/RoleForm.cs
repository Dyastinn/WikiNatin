using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Roles;

// Error messages are names in RolesText.resx.
public class RoleForm
{
    [Required(ErrorMessage = "Roles.NameRequired")]
    [StringLength(100, ErrorMessage = "Roles.NameTooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Name { get; set; }
}
