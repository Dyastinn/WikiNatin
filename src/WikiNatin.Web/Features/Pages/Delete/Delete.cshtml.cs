using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Pages;

public class DeleteModel(
    RequireAccessHandler requireAccess,
    GetPlaceHandler getPlace,
    GetPageHandler getPage,
    DeletePageHandler deletePage) : PageModel
{
    public PageDetails Details { get; private set; } = null!;

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNode(id), AccessLevel.Manage), cancellationToken);
        var details = await getPage.HandleAsync(new GetPageQuery(id, UserId), cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        Details = details;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        var deleted = await deletePage.HandleAsync(new DeletePageCommand(id, UserId), cancellationToken);
        if (deleted is null)
        {
            return NotFound();
        }

        this.ShowMessage("Pages.Deleted");
        var place = await getPlace.HandleAsync(
            new GetPlaceQuery(UserId, AccessPlace.ForNew(deleted.SpaceId, deleted.SectionId)), cancellationToken);
        return LocalRedirect(Url.GetPlaceUrl(place));
    }
}
