using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WikiNatin.Web.Features.Sections;

// Only a piece of HTML: what is in one section. htmx asks for it when a section is opened in the sidebar.
public class TreeModel(GetSectionHandler getSection, ListChildrenHandler listChildren) : PageModel
{
    public TreeLevel Level { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var section = await getSection.HandleAsync(new GetSectionQuery(id), cancellationToken);
        if (section is null)
        {
            return NotFound();
        }

        var children = await listChildren.HandleAsync(
            new ListChildrenQuery(section.SpaceId, id, 1), cancellationToken);
        Level = new TreeLevel(
            section.SpaceId,
            id,
            [.. children.Items.Select(child => new TreeItem(child.Id, child.Kind, child.Title))],
            children.HasMore);
        return Page();
    }
}
