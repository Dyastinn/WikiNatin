using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Search;

// Error messages are names in SearchText.resx. It can be empty.
public class VariantsForm
{
    [StringLength(50_000, ErrorMessage = "Search.VariantsTooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Groups { get; set; }
}
