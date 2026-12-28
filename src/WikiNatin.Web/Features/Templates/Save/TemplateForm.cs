using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Templates;

// Error messages are names in TemplatesText.resx.
public class TemplateForm
{
    [Required(ErrorMessage = "Templates.NameRequired")]
    [StringLength(100, ErrorMessage = "Templates.NameTooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Name { get; set; }
}
