using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Roles;

public class DeleteModel(GetRoleHandler getRole, DeleteRoleHandler deleteRole) : PageModel
{
    public RoleDetails Details { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var details = await getRole.HandleAsync(new GetRoleQuery(id), cancellationToken);
        if (details is null || details.IsAdmin)
        {
            return NotFound();
        }

        Details = details;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!await deleteRole.HandleAsync(new DeleteRoleCommand(id), cancellationToken))
        {
            return NotFound();
        }

        this.ShowMessage("Roles.Deleted");
        return RedirectToPage("/Roles/List/List");
    }
}
