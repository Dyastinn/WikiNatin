using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Accounts;

public class ForgotPasswordForm
{
    [Required(ErrorMessage = "Accounts.EmailRequired")]
    [EmailAddress(ErrorMessage = "Accounts.EmailWrong")]
    [StringLength(200, ErrorMessage = "Accounts.TooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    [DataType(DataType.EmailAddress)]
    public string? Email { get; set; }
}
