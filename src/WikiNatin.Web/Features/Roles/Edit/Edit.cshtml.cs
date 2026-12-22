using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Roles;

public class EditModel(
    GetRoleHandler getRole, ListMembersHandler listMembers, RenameRoleHandler renameRole, IStringLocalizer text) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    [BindProperty]
    public RoleForm Form { get; set; } = new();

    public RoleDetails Details { get; private set; } = null!;

    public PagedList<MemberSummary> Members { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var result = await ShowAsync(id, cancellationToken);
        Form = new RoleForm { Name = Details?.Name };
        return result;
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await ShowAsync(id, cancellationToken);
        }

        switch (await renameRole.HandleAsync(new RenameRoleCommand(id, Form.Name!)))
        {
            case RenameRoleResult.NotFound:
                return NotFound();

            case RenameRoleResult.NameTaken:
                ModelState.AddModelError("Form.Name", text["Roles.NameTaken"]);
                return await ShowAsync(id, cancellationToken);

            default:
                this.ShowMessage("Roles.Saved");
                return RedirectToPage("/Roles/List/List");
        }
    }

    private async Task<IActionResult> ShowAsync(long id, CancellationToken cancellationToken)
    {
        var details = await getRole.HandleAsync(new GetRoleQuery(id), cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        Details = details;
        Members = await listMembers.HandleAsync(new ListMembersQuery(id, PageNumber), cancellationToken);
        return Page();
    }
}
