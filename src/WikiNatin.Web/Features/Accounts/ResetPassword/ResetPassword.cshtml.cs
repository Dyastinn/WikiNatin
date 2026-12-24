using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Accounts;

// Where the link in the email leads. Opening it changes nothing, because mail programs open links too, to check them.
[AllowAnonymous]
public class ResetPasswordModel(
    ResetLinks links, SetForgottenPasswordHandler setPassword, AddressLimit limit, IStringLocalizer text) : PageModel
{
    [BindProperty(Name = "user", SupportsGet = true)]
    public long UserId { get; set; }

    [BindProperty(Name = "code", SupportsGet = true)]
    public string? Code { get; set; }

    [BindProperty]
    public NewPasswordForm Form { get; set; } = new();

    public bool IsExpired { get; private set; }

    public bool HasTooManyTries { get; private set; }

    public async Task OnGetAsync()
    {
        IsExpired = await links.FindUserAsync(UserId, Code) is null;
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!limit.TryUse(LimitedAction.ResetPassword, HttpContext.Connection.RemoteIpAddress))
        {
            HasTooManyTries = true;
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return Page();
        }

        await OnGetAsync();
        if (IsExpired || !ModelState.IsValid)
        {
            return Page();
        }

        switch (await setPassword.HandleAsync(
            new SetForgottenPasswordCommand(UserId, Code!, Form.NewPassword!), cancellationToken))
        {
            case SetForgottenPasswordResult.LinkExpired:
                IsExpired = true;
                return Page();

            case SetForgottenPasswordResult.TooCommon:
                ModelState.AddModelError("Form.NewPassword", text["Accounts.PasswordCommon"]);
                return Page();

            default:
                this.ShowMessage("Accounts.PasswordChanged");
                return RedirectToPage("/Accounts/SignIn/SignIn");
        }
    }
}
