using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Users;

// Only who can manage users can open the pages in this folder (Program.cs).
public class ListModel(ListUsersHandler listUsers) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    public PagedList<UserSummary> Users { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Users = await listUsers.HandleAsync(new ListUsersQuery(PageNumber), cancellationToken);
}
