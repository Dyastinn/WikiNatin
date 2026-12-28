using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// Signing in with the Windows account. The first time, this answers "who are you?". The browser then opens it again with
// the answer, without showing anything on a computer of the company. Only shows something when it didn't work.
[AllowAnonymous]
public class WindowsModel(
    SignInWithWindowsHandler signIn,
    WindowsLoginSettings settings,
    IAuthenticationSchemeProvider schemes,
    IStringLocalizer text,
    ILogger<WindowsModel> logger) : PageModel
{
    // The page someone wanted to open.
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string Problem { get; private set; } = "";

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!settings.IsOn)
        {
            return NotFound();
        }

        if (await schemes.GetSchemeAsync(WindowsLogin.Scheme) is null)
        {
            logger.LogError("WindowsLogin is on, but Windows authentication is not on in IIS. Run: wikinatin sign-in windows");
            return Refuse("Accounts.WindowsNotReady");
        }

        var person = (await HttpContext.AuthenticateAsync(WindowsLogin.Scheme)).Principal;
        if (person?.FindFirstValue(ClaimTypes.PrimarySid) is not { } id)
        {
            // The browser shows this page only when it has no answer, such as after Cancel.
            await HttpContext.ChallengeAsync(WindowsLogin.Scheme);
            return Refuse("Accounts.WindowsNoAnswer");
        }

        if (!await signIn.HandleAsync(new SignInWithWindowsCommand(id), cancellationToken))
        {
            return Refuse("Accounts.WindowsUnknown", person.Identity!.Name ?? "");
        }

        WindowsLogin.Remember(Response);
        return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
    }

    // Also forgets it, or the sign-in page would lead straight back here instead of asking for a password.
    private PageResult Refuse(string textName, params object[] values)
    {
        WindowsLogin.Forget(Response);
        Problem = text[textName, values];
        return Page();
    }
}
