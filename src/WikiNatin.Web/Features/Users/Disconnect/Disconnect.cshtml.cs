using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

// Has no page of its own. The button is on the page of the user.
public class DisconnectModel(DisconnectUserHandler disconnectUser) : PageModel
{
    public IActionResult OnGet() => NotFound();

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        switch (await disconnectUser.HandleAsync(new DisconnectUserCommand(id, User.GetUserId()), cancellationToken))
        {
            case DisconnectUserResult.NotFound:
                return NotFound();

            case DisconnectUserResult.Refused:
                return Forbid();

            default:
                this.ShowMessage("Users.WasDisconnected");
                return RedirectToPage("/Users/Edit/Edit", new { id });
        }
    }
}
