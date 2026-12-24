using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Sections;

public class DeleteModel(
    RequireAccessHandler requireAccess,
    GetPlaceHandler getPlace,
    GetSectionHandler getSection,
    CountInsideHandler countInside,
    ListInsideHandler listInside,
    DeleteSectionHandler deleteSection) : PageModel
{
    public SectionDetails Section { get; private set; } = null!;

    // What is deleted together with the section.
    public InsideCount Inside { get; private set; } = null!;

    public InsideList Items { get; private set; } = null!;

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNode(id), AccessLevel.Manage), cancellationToken);
        var section = await getSection.HandleAsync(new GetSectionQuery(id, UserId), cancellationToken);
        if (section is null)
        {
            return NotFound();
        }

        Section = section;
        Inside = await countInside.HandleAsync(new CountInsideQuery(section.SpaceId, id, UserId), cancellationToken);
        Items = await listInside.HandleAsync(new ListInsideQuery(section.SpaceId, id, UserId), cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        var deleted = await deleteSection.HandleAsync(new DeleteSectionCommand(id, UserId), cancellationToken);
        if (deleted is null)
        {
            return NotFound();
        }

        this.ShowMessage("Sections.Deleted");
        var place = await getPlace.HandleAsync(
            new GetPlaceQuery(UserId, AccessPlace.ForNew(deleted.SpaceId, deleted.ParentId)), cancellationToken);
        return LocalRedirect(Url.GetPlaceUrl(place));
    }
}
