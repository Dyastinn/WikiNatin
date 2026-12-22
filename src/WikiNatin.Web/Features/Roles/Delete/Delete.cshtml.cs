using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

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

        if (!details.CanBeChangedBy(User))
        {
            return Forbid();
        }

        Details = details;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        switch (await deleteRole.HandleAsync(new DeleteRoleCommand(id, User.GetUserId()!.Value), cancellationToken))
        {
            case DeleteRoleResult.NotFound:
                return NotFound();

            case DeleteRoleResult.Refused:
                return Forbid();

            default:
                this.ShowMessage("Roles.Deleted");
                return RedirectToPage("/Roles/List/List");
        }
    }
}
