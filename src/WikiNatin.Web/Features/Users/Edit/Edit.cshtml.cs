using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Roles;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

public class EditModel(
    GetUserHandler getUser,
    ListRoleChoicesHandler listRoleChoices,
    EditUserHandler editUser,
    WindowsLoginSettings windowsLogin,
    IStringLocalizer text) : PageModel
{
    [BindProperty]
    public UserForm Form { get; set; } = new();

    [BindProperty]
    public List<long> RoleIds { get; set; } = [];

    // People choose their own picture. Others can only take it away.
    [BindProperty]
    public bool RemovePicture { get; set; }

    public IReadOnlyList<RoleChoice> Roles { get; private set; } = [];

    public bool HasWindowsLogin => windowsLogin.IsOn;

    public bool IsLastAdmin { get; private set; }

    public UserDetails Details { get; private set; } = null!;

    public bool IsSelf => Details.Id == User.GetUserId();

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (!Details.CanBeChangedBy(User))
        {
            return Forbid();
        }

        Form = new UserForm { Name = Details.Name, Email = Details.Email, WindowsAccount = Details.WindowsAccount };
        RoleIds = [.. Details.RoleIds];
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (!Details.CanBeChangedBy(User))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var command = new EditUserCommand(
            id, Form.Name!, Form.Email!, RoleIds, User.GetUserId(), RemovePicture, HasWindowsLogin ? Form.WindowsAccount ?? "" : null);
        switch (await editUser.HandleAsync(command, cancellationToken))
        {
            case EditUserResult.NotFound:
                return NotFound();

            case EditUserResult.Refused:
                return Forbid();

            case EditUserResult.LastAdmin:
                IsLastAdmin = true;
                return Page();

            case EditUserResult.EmailTaken:
                ModelState.AddModelError("Form.Email", text["Users.EmailTaken"]);
                return Page();

            case EditUserResult.WindowsAccountUnknown:
                ModelState.AddModelError("Form.WindowsAccount", text["Users.WindowsAccountUnknown"]);
                return Page();

            case EditUserResult.WindowsAccountTaken:
                ModelState.AddModelError("Form.WindowsAccount", text["Users.WindowsAccountTaken"]);
                return Page();

            default:
                this.ShowMessage("Users.Saved");
                return RedirectToPage("/Users/List/List");
        }
    }

    private async Task<bool> LoadAsync(long id, CancellationToken cancellationToken)
    {
        var details = await getUser.HandleAsync(new GetUserQuery(id), cancellationToken);
        Details = details!;
        Roles = await listRoleChoices.HandleAsync(cancellationToken);
        return details is not null;
    }
}
