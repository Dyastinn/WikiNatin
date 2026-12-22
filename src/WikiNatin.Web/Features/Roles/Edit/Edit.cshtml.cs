using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Roles;

public class EditModel(GetRoleHandler getRole, EditRoleHandler editRole, IStringLocalizer text) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public RoleForm Form { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var role = await getRole.HandleAsync(new GetRoleQuery(Id), cancellationToken);
        if (role is null || role.IsAdmin)
        {
            return NotFound();
        }

        if (!role.CanBeChangedBy(User))
        {
            return Forbid();
        }

        Form = new RoleForm { Name = role.Name, Description = role.Description };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var command = new EditRoleCommand(Id, Form.Name!, Form.Description, User.GetUserId()!.Value);
        switch (await editRole.HandleAsync(command, cancellationToken))
        {
            case EditRoleResult.NotFound:
                return NotFound();

            case EditRoleResult.Refused:
                return Forbid();

            case EditRoleResult.NameTaken:
                ModelState.AddModelError("Form.Name", text["Roles.NameTaken"]);
                return Page();

            default:
                this.ShowMessage("Roles.Saved");
                return RedirectToPage("/Roles/View/View", new { id = Id });
        }
    }
}
