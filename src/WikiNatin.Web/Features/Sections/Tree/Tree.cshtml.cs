using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Sections;

// Only a piece of HTML: what is in one section. htmx asks for it when a section is opened in the sidebar.
public class TreeModel(GetSectionHandler getSection, GetTreeHandler getTree) : PageModel
{
    public TreeLevel Level { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var section = await getSection.HandleAsync(new GetSectionQuery(id, userId), cancellationToken);
        if (section is null)
        {
            return NotFound();
        }

        Level = await getTree.HandleAsync(new GetTreeQuery(section.SpaceId, userId, [], null, [], id), cancellationToken);
        return Page();
    }
}
