using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Roles;

// Only who can manage users can open the pages in this folder (Program.cs).
public class ListModel(ListRolesHandler listRoles) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public PagedList<RoleDetails> Roles { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Roles = await listRoles.HandleAsync(new ListRolesQuery(PageNumber), cancellationToken);
}
