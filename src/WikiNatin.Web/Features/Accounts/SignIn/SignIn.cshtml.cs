using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

[AllowAnonymous]
public class SignInModel(SignInHandler signIn, DatabaseStatus database) : PageModel
{
    [BindProperty]
    public SignInForm Form { get; set; } = new();

    // The page someone wanted to open.
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public bool IsRefused { get; private set; }

    public bool IsDatabaseReady { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (User.Identity!.IsAuthenticated)
        {
            return GoBack();
        }

        IsDatabaseReady = await database.IsReadyAsync(cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        IsDatabaseReady = await database.IsReadyAsync(cancellationToken);
        if (!ModelState.IsValid || !IsDatabaseReady)
        {
            return Page();
        }

        if (!await signIn.HandleAsync(new SignInCommand(Form.Email!, Form.Password!, Form.IsRemembered)))
        {
            IsRefused = true;
            return Page();
        }

        return GoBack();
    }

    // Only to our own pages. A link with another address could lead people to a copy of this site.
    private LocalRedirectResult GoBack() => LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
}
