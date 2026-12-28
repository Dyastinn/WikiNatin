using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Accounts;

// Only there until the first account exists (SetupFilter).
[AllowAnonymous]
public class SetupModel(
    CreateFirstAdminHandler createFirstAdmin, SignInHandler signIn, IStringLocalizer text) : PageModel
{
    [BindProperty]
    public SetupForm Form { get; set; } = new();

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var command = new CreateFirstAdminCommand(Form.Name!, Form.Email!, Form.Password!);
        switch (await createFirstAdmin.HandleAsync(command, cancellationToken))
        {
            case CreateFirstAdminResult.AlreadySetUp:
                return NotFound();

            case CreateFirstAdminResult.PasswordTooCommon:
                ModelState.AddModelError("Form.Password", text["Accounts.PasswordCommon"]);
                return Page();
        }

        await signIn.HandleAsync(new SignInCommand(Form.Email!, Form.Password!, IsRemembered: false));
        this.ShowMessage("Accounts.SetupDone");
        return RedirectToPage("/Index");
    }
}
