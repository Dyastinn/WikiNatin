using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Roles;

public class RenameModel(GetRoleHandler getRole, RenameRoleHandler renameRole, IStringLocalizer text) : PageModel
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

        Form = new RoleForm { Name = role.Name };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        switch (await renameRole.HandleAsync(new RenameRoleCommand(Id, Form.Name!)))
        {
            case RenameRoleResult.NotFound:
                return NotFound();

            case RenameRoleResult.NameTaken:
                ModelState.AddModelError("Form.Name", text["Roles.NameTaken"]);
                return Page();

            default:
                this.ShowMessage("Roles.Saved");
                return RedirectToPage("/Roles/View/View", new { id = Id });
        }
    }
}
