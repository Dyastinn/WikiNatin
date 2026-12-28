using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// Has no page of its own. The button is in the account menu (_AccountMenu.cshtml).
public class SignOutModel(SignInManager<User> signInManager) : PageModel
{
    public IActionResult OnGet() => NotFound();

    public async Task<IActionResult> OnPostAsync()
    {
        await signInManager.SignOutAsync();
        WindowsLogin.Forget(Response); // Otherwise the sign-in page would sign in again right away.
        return RedirectToPage("/Accounts/SignIn/SignIn");
    }
}
