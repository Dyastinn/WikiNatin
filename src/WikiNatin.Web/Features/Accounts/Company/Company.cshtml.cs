using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// Signing in with the company account. The link on the sign-in page opens this, which sends the browser to the company. It
// comes back through CompanyLogin.CallbackPath to OnGetDoneAsync. Only shows something when it didn't work.
[AllowAnonymous]
public class CompanyModel(
    SignInWithCompanyHandler signIn,
    IOptions<CompanyLoginSettings> settings,
    IStringLocalizer text,
    ILogger<CompanyModel> logger) : PageModel
{
    // The page someone wanted to open.
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string Problem { get; private set; } = "";

    public override void OnPageHandlerExecuting(PageHandlerExecutingContext context)
    {
        if (!settings.Value.IsOn)
        {
            context.Result = NotFound();
        }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        try
        {
            await HttpContext.ChallengeAsync(CompanyLogin.Scheme, new AuthenticationProperties
            {
                RedirectUri = Url.Page("/Accounts/Company/Company", "Done", new { ReturnUrl }),
            });
            return new EmptyResult();
        }
        catch (InvalidOperationException error)
        {
            // The server can't reach the address of the company, or it is wrong.
            logger.LogError(error, "The company login doesn't answer.");
            return OnGetFailed();
        }
    }

    public async Task<IActionResult> OnGetDoneAsync(CancellationToken cancellationToken)
    {
        var answer = await HttpContext.AuthenticateAsync(IdentityConstants.ExternalScheme);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        if (answer.Principal is not { } person)
        {
            return RedirectToPage("/Accounts/SignIn/SignIn"); // Such as this address in the history of the browser.
        }

        if (CompanyAccount.Read(person, settings.Value.Authority!) is not { } account)
        {
            logger.LogWarning("Company sign-in refused: it has no email that counts.");
            Problem = text["Accounts.CompanyNoEmail"];
            return Page();
        }

        if (!await signIn.HandleAsync(new SignInWithCompanyCommand(account), cancellationToken))
        {
            Problem = text["Accounts.CompanyUnknown", account.Email];
            return Page();
        }

        return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
    }

    public IActionResult OnGetFailed()
    {
        Problem = text["Accounts.CompanyFailed"];
        return Page();
    }
}
