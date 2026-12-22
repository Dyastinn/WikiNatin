using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;

namespace WikiNatin.Web.Features.Users;

public class NewModel(CreateUserHandler createUser, IStringLocalizer text) : PageModel
{
    [BindProperty]
    public UserForm Form { get; set; } = new();

    // Set once the user exists. Then the page shows the password instead of the form.
    public CreatedUser? Created { get; private set; }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var created = await createUser.HandleAsync(new CreateUserCommand(Form.Name!, Form.Email!));
        if (created.Result == SaveUserResult.EmailTaken)
        {
            ModelState.AddModelError("Form.Email", text["Users.EmailTaken"]);
            return Page();
        }

        // Not a redirect, because the password must not be stored anywhere to show it on another page.
        Response.Headers.CacheControl = "no-store";
        Created = created;
        return Page();
    }
}
