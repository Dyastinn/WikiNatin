using System.ComponentModel.DataAnnotations;

namespace WikiNatin.Web.Features.Spaces;

// What a person fills in to create or edit a space. Error messages are names in UiText.resx.
public class SpaceForm
{
    [Required(ErrorMessage = "Spaces.NameRequired")]
    [StringLength(200, ErrorMessage = "Spaces.NameTooLong")]
    public string? Name { get; set; }

    [StringLength(1000, ErrorMessage = "Spaces.DescriptionTooLong")]
    public string? Description { get; set; }
}
