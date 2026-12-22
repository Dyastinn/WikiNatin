using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Files;

// Error messages are names in FilesText.resx.
public class LimitsForm
{
    // How big is allowed depends on the server, so the handler checks that.
    [Required(ErrorMessage = "Files.NumberRequired")]
    public int? MaxMegabytes { get; set; }

    [Required(ErrorMessage = "Files.NumberRequired")]
    [Range(1, 1000, ErrorMessage = "Files.MaxFilesRange")]
    public int? MaxFiles { get; set; }

    [Required(ErrorMessage = "Files.TypesRequired")]
    [StringLength(500, ErrorMessage = "Files.TypesTooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Types { get; set; }
}
