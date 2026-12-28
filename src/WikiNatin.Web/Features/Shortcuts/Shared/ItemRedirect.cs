using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Shortcuts;

public static class ItemRedirect
{
    // Back to the section or page that the button was on.
    public static IActionResult RedirectToItem(this PageModel page, long id, PlaceDetails item) =>
        item.Kind == NodeKind.Page
            ? page.RedirectToPage("/Pages/View/View", new { id, slug = Slug.From(item.Name, "page") })
            : page.RedirectToPage("/Sections/View/View", new { id, slug = Slug.From(item.Name, "section") });
}
