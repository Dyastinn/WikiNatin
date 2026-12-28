using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// The answer is the same for every email, and takes as long, so nobody can find out here which ones have an account.
[AllowAnonymous]
public class ForgotPasswordModel(ResetLinkQueue queue, AddressLimit limit, MailSender mail, DatabaseStatus database) : PageModel
{
    [BindProperty]
    public ForgotPasswordForm Form { get; set; } = new();

    // False when the server has no email set up.
    public bool CanSend => mail.IsOn;

    public bool HasTooManyTries { get; private set; }

    public bool IsAsked { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (User.Identity!.IsAuthenticated)
        {
            return LocalRedirect("/");
        }

        // The keys that protect the form are in the database. The sign-in page says what is wrong.
        return await database.IsReadyAsync(cancellationToken) ? Page() : RedirectToPage("/Accounts/SignIn/SignIn");
    }

    public IActionResult OnPost()
    {
        if (ModelState.IsValid && CanSend)
        {
            if (!limit.TryUse(LimitedAction.ForgotPassword, HttpContext.Connection.RemoteIpAddress))
            {
                HasTooManyTries = true;
                Response.StatusCode = StatusCodes.Status429TooManyRequests;
                return Page();
            }

            queue.Add(Form.Email!);
            IsAsked = true;
        }

        return Page();
    }
}
