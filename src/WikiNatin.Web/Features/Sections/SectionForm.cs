using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// What a person fills in to create a section. Error messages are names in SectionsText.resx.
public class SectionForm
{
    [Required(ErrorMessage = "Sections.NameRequired")]
    [StringLength(200, ErrorMessage = "Sections.NameTooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Name { get; set; }
}
