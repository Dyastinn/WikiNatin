using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

public class PasswordForm : NewPasswordForm
{
    [Required(ErrorMessage = "Accounts.PasswordRequired")]
    [StringLength(IdentityServices.PasswordMaxLength, ErrorMessage = "Accounts.TooLong")]
    [DataType(DataType.Password)]
    public string? CurrentPassword { get; set; }
}
