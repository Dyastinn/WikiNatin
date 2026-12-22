using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Accounts;

// What others see of someone.
public class ProfileForm
{
    [Required(ErrorMessage = "Accounts.NameRequired")]
    [StringLength(200, ErrorMessage = "Accounts.TooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Name { get; set; }

    // Without one, the user keeps the picture they have, or their color.
    public IFormFile? Picture { get; set; }

    public bool RemovePicture { get; set; }
}
