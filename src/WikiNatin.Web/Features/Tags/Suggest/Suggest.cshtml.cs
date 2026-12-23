using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Tags;

// Answers tags.js while someone types a tag, as ?q=vp.
public class SuggestModel(SuggestTagsHandler suggestTags) : PageModel
{
    public async Task<IActionResult> OnGetAsync(string? q, CancellationToken cancellationToken) =>
        new JsonResult(await suggestTags.HandleAsync(new SuggestTagsQuery(User.GetUserId()!.Value, q), cancellationToken));
}
