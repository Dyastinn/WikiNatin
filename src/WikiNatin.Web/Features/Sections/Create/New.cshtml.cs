using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Spaces;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Sections;

public class NewModel(
    GetSpaceHandler getSpace,
    CheckPlaceHandler checkPlace,
    GetPathHandler getPath,
    CreateSectionHandler createSection) : PageModel
{
    // The section to create it in, as ?section=5. Without it, the top level of the space.
    [BindProperty(SupportsGet = true, Name = "section")]
    public long? SectionId { get; set; }

    // The item to put it below, as ?below=7. Without it, the end.
    [BindProperty(SupportsGet = true, Name = "below")]
    public long? BelowId { get; set; }

    [BindProperty]
    public SectionForm Form { get; set; } = new();

    public SpaceSummary Space { get; private set; } = null!;

    public IReadOnlyList<PathSection> Path { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(long spaceId, CancellationToken cancellationToken)
    {
        var space = await getSpace.HandleAsync(new GetSpaceQuery(spaceId), cancellationToken);
        if (space is null
            || !await checkPlace.HandleAsync(new CheckPlaceQuery(spaceId, SectionId), cancellationToken))
        {
            return NotFound();
        }

        Space = space;
        Path = await getPath.HandleAsync(new GetPathQuery(SectionId), cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long spaceId, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await OnGetAsync(spaceId, cancellationToken);
        }

        var id = await createSection.HandleAsync(
            new CreateSectionCommand(spaceId, SectionId, Form.Name!, User.GetUserId(), BelowId), cancellationToken);
        if (id is null)
        {
            return NotFound();
        }

        this.ShowMessage("Sections.Created");
        return RedirectToPage("/Sections/View/View", new { id });
    }
}
