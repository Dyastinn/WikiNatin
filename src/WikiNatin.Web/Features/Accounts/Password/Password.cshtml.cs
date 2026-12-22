using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

public class PasswordModel(ChangePasswordHandler changePassword, IStringLocalizer text) : PageModel
{
    [BindProperty]
    public PasswordForm Form { get; set; } = new();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await changePassword.HandleAsync(
            new ChangePasswordCommand(User.GetUserId()!.Value, Form.CurrentPassword!, Form.NewPassword!));
        switch (result)
        {
            case ChangePasswordResult.WrongPassword:
                ModelState.AddModelError("Form.CurrentPassword", text["Accounts.PasswordWrong"]);
                return Page();

            case ChangePasswordResult.SamePassword:
                ModelState.AddModelError("Form.NewPassword", text["Accounts.PasswordSame"]);
                return Page();

            case ChangePasswordResult.TooCommon:
                ModelState.AddModelError("Form.NewPassword", text["Accounts.PasswordCommon"]);
                return Page();

            default:
                this.ShowMessage("Accounts.PasswordChanged");
                return RedirectToPage("/Index");
        }
    }
}
