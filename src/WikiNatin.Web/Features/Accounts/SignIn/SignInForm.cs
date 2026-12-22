using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// Only checks what would be a waste to look up. It doesn't say more about what is wrong.
public class SignInForm
{
    [Required(ErrorMessage = "Accounts.EmailRequired")]
    [StringLength(200, ErrorMessage = "Accounts.TooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    [DataType(DataType.EmailAddress)]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Accounts.PasswordRequired")]
    [StringLength(IdentityServices.PasswordMaxLength, ErrorMessage = "Accounts.TooLong")]
    [DataType(DataType.Password)]
    public string? Password { get; set; }

    // Without it, closing the browser signs out.
    public bool IsRemembered { get; set; }
}
