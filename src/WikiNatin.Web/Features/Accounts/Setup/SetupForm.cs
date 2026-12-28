using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// Error messages are names in AccountsText.resx.
public class SetupForm
{
    [Required(ErrorMessage = "Accounts.NameRequired")]
    [StringLength(200, ErrorMessage = "Accounts.TooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Name { get; set; }

    [Required(ErrorMessage = "Accounts.EmailRequired")]
    [EmailAddress(ErrorMessage = "Accounts.EmailWrong")]
    [StringLength(200, ErrorMessage = "Accounts.TooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Accounts.PasswordRequired")]
    [StringLength(
        IdentityServices.PasswordMaxLength,
        MinimumLength = IdentityServices.PasswordMinLength,
        ErrorMessage = "Accounts.PasswordLength")]
    [DataType(DataType.Password)]
    public string? Password { get; set; }

    // A typing mistake would lock the only Admin out.
    [Required(ErrorMessage = "Accounts.PasswordRequired")]
    [Compare(nameof(Password), ErrorMessage = "Accounts.PasswordsDiffer")]
    [DataType(DataType.Password)]
    public string? RepeatPassword { get; set; }
}
