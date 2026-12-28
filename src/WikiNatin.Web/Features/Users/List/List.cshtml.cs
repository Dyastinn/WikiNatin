using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Users;

// Only who can manage users can open the pages in this folder (Program.cs).
public class ListModel(ListUsersHandler listUsers) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Words { get; set; }

    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // How many rows: 10, 25, 50, 100 or all.
    [BindProperty(SupportsGet = true)]
    public string? Size { get; set; }

    public CountedList<UserSummary> Users { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Users = await listUsers.HandleAsync(new ListUsersQuery(Words, PageNumber, TableSize.Parse(Size)), cancellationToken);
}
