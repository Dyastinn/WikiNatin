using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Users;

// The button is on the page of the user. This page only shows the new password, once.
public class ResetPasswordModel(ResetPasswordHandler resetPassword) : PageModel
{
    public NewPassword Password { get; private set; } = null!;

    public IActionResult OnGet() => NotFound();

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        // Your own password you change yourself, with the old one. The button isn't shown for yourself.
        if (id == User.GetUserId())
        {
            return BadRequest();
        }

        var result = await resetPassword.HandleAsync(
            new ResetPasswordCommand(id, User.GetUserId()!.Value), cancellationToken);
        if (result.IsRefused)
        {
            return Forbid();
        }

        if (result.Password is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        Password = result.Password;
        return Page();
    }
}
