using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Spaces;

// What a person fills in to create or edit a space. Error messages are names in SpacesText.resx.
public class SpaceForm
{
    [Required(ErrorMessage = "Spaces.NameRequired")]
    [StringLength(200, ErrorMessage = "Spaces.NameTooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Name { get; set; }

    [StringLength(1000, ErrorMessage = "Spaces.DescriptionTooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Description { get; set; }
}
