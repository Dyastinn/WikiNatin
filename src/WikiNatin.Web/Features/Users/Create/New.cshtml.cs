using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Roles;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

public class NewModel(
    CreateUserHandler createUser,
    ListRoleChoicesHandler listRoleChoices,
    WindowsLoginSettings windowsLogin,
    IStringLocalizer text) : PageModel
{
    [BindProperty]
    public UserForm Form { get; set; } = new();

    [BindProperty]
    public List<long> RoleIds { get; set; } = [];

    public IReadOnlyList<RoleChoice> Roles { get; private set; } = [];

    public bool HasWindowsLogin => windowsLogin.IsOn;

    // Set once the user exists. Then the page shows the password instead of the form.
    public CreatedUser? Created { get; private set; }

    public Task<IActionResult> OnGetAsync(CancellationToken cancellationToken) => ShowAsync(cancellationToken);

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await ShowAsync(cancellationToken);
        }

        var windowsAccount = HasWindowsLogin ? Form.WindowsAccount : null;
        var result = await createUser.HandleAsync(
            new CreateUserCommand(Form.Name!, Form.Email!, RoleIds, User.GetUserId(), windowsAccount), cancellationToken);
        if (result.IsRefused)
        {
            return Forbid();
        }

        if (result.User is null)
        {
            var (field, problem) = result.WindowsAccount switch
            {
                SetWindowsAccountResult.Unknown => ("Form.WindowsAccount", "Users.WindowsAccountUnknown"),
                SetWindowsAccountResult.Taken => ("Form.WindowsAccount", "Users.WindowsAccountTaken"),
                _ => ("Form.Email", "Users.EmailTaken"),
            };
            ModelState.AddModelError(field, text[problem]);
            return await ShowAsync(cancellationToken);
        }

        // Not a redirect, because the password must not be stored anywhere to show it on another page.
        Response.Headers.CacheControl = "no-store";
        Created = result.User;
        return Page();
    }

    private async Task<IActionResult> ShowAsync(CancellationToken cancellationToken)
    {
        Roles = await listRoleChoices.HandleAsync(cancellationToken);
        return Page();
    }
}
