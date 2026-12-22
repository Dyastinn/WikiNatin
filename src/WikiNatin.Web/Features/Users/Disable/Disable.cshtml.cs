using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

// Has no page of its own. The button is on the page of the user.
public class DisableModel(DisableUserHandler disableUser) : PageModel
{
    [BindProperty, BindRequired]
    public bool IsDisabled { get; set; }

    public IActionResult OnGet() => NotFound();

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        var result = await disableUser.HandleAsync(
            new DisableUserCommand(id, IsDisabled, User.GetUserId()!.Value), cancellationToken);
        switch (result)
        {
            case DisableUserResult.NotFound:
                return NotFound();

            // The button isn't shown for yourself, so only a tampered form or a rare coincidence gets here.
            case DisableUserResult.NotAllowed:
                return BadRequest();

            case DisableUserResult.Refused:
                return Forbid();

            default:
                this.ShowMessage(IsDisabled ? "Users.WasDisabled" : "Users.WasEnabled");
                return RedirectToPage("/Users/Edit/Edit", new { id });
        }
    }
}
