using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Sections;

public class NewModel(
    RequireAccessHandler requireAccess,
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

    // The section or space to create it in.
    public PlaceDetails Place { get; private set; } = null!;

    public IReadOnlyList<PathSection> Path { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(long spaceId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(userId, AccessPlace.ForNew(spaceId, SectionId), AccessLevel.Edit), cancellationToken);
        if (place.SpaceId != spaceId || place.Kind == NodeKind.Page)
        {
            return NotFound();
        }

        Place = place;
        Path = await getPath.HandleAsync(new GetPathQuery(SectionId, userId), cancellationToken);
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
