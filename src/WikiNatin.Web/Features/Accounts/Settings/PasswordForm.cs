using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

public class PasswordForm
{
    [Required(ErrorMessage = "Accounts.PasswordRequired")]
    [StringLength(IdentityServices.PasswordMaxLength, ErrorMessage = "Accounts.TooLong")]
    [DataType(DataType.Password)]
    public string? CurrentPassword { get; set; }

    [Required(ErrorMessage = "Accounts.PasswordRequired")]
    [StringLength(
        IdentityServices.PasswordMaxLength,
        MinimumLength = IdentityServices.PasswordMinLength,
        ErrorMessage = "Accounts.PasswordLength")]
    [DataType(DataType.Password)]
    public string? NewPassword { get; set; }

    [Required(ErrorMessage = "Accounts.PasswordRequired")]
    [Compare(nameof(NewPassword), ErrorMessage = "Accounts.PasswordsDiffer")]
    [DataType(DataType.Password)]
    public string? RepeatPassword { get; set; }
}
