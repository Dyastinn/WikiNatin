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

    [StringLength(200, ErrorMessage = "Roles.DescriptionTooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Description { get; set; }

    // Null when it is empty, so a page knows there is nothing to show.
    public static string? Clean(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
