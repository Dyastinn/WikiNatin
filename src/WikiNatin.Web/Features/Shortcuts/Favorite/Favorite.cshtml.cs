using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Shortcuts;

// Has no page of its own. The button is on the section or page (_FavoriteButton.cshtml).
public class FavoriteModel(SetFavoriteHandler setFavorite) : PageModel
{
    [BindProperty]
    public bool IsFavorite { get; set; }

    public IActionResult OnGet() => NotFound();

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        var place = await setFavorite.HandleAsync(
            new SetFavoriteCommand(User.GetUserId()!.Value, id, IsFavorite), cancellationToken);
        this.ShowMessage(IsFavorite ? "Shortcuts.Added" : "Shortcuts.Removed");
        return place.Kind == NodeKind.Page
            ? RedirectToPage("/Pages/View/View", new { id, slug = Slug.From(place.Name, "page") })
            : RedirectToPage("/Sections/View/View", new { id, slug = Slug.From(place.Name, "section") });
    }
}
