using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Sections;

namespace WikiNatin.Web.Features.Pages;

// The id finds the page. The slug is only there to be read (D6).
public class ViewModel(GetPageHandler getPage, GetPathHandler getPath, GetTreeHandler getTree) : PageModel
{
    public PageDetails Details { get; private set; } = null!;

    // The sections the page is in.
    public IReadOnlyList<PathSection> Path { get; private set; } = [];

    public TreeLevel Tree { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var details = await getPage.HandleAsync(new GetPageQuery(id), cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        Details = details;
        Path = await getPath.HandleAsync(new GetPathQuery(details.SectionId), cancellationToken);
        Tree = await getTree.HandleAsync(
            new GetTreeQuery(
                details.SpaceId, [.. Path.Select(section => section.Id)], id, OpenSections.Read(Request)), cancellationToken);
        return Page();
    }
}
