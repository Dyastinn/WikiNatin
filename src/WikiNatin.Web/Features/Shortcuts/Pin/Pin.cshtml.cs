using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Shortcuts;

// Only for an Admin (Program.cs). Has no page of its own. The button is on the section or page (_PinButton.cshtml).
public class PinModel(SetPinHandler setPin) : PageModel
{
    [BindProperty]
    public bool IsPinned { get; set; }

    public IActionResult OnGet() => NotFound();

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        var (place, isSaved) = await setPin.HandleAsync(
            new SetPinCommand(User.GetUserId()!.Value, id, IsPinned), cancellationToken);
        this.ShowMessage(!isSaved ? "Shortcuts.TooManyPinned" : IsPinned ? "Shortcuts.PinAdded" : "Shortcuts.PinRemoved");
        return place.Kind == NodeKind.Page
            ? RedirectToPage("/Pages/View/View", new { id, slug = Slug.From(place.Name, "page") })
            : RedirectToPage("/Sections/View/View", new { id, slug = Slug.From(place.Name, "section") });
    }
}
