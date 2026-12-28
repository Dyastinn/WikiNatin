using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Users;

// What an Admin fills in to create or change a user. Error messages are names in UsersText.resx.
public class UserForm
{
    [Required(ErrorMessage = "Users.NameRequired")]
    [StringLength(200, ErrorMessage = "Users.TooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Name { get; set; }

    [Required(ErrorMessage = "Users.EmailRequired")]
    [EmailAddress(ErrorMessage = "Users.EmailWrong")]
    [StringLength(200, ErrorMessage = "Users.TooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Email { get; set; }

    // Such as "COMPANY\ana". Only in the form when people sign in with Windows.
    [StringLength(200, ErrorMessage = "Users.TooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? WindowsAccount { get; set; }
}
