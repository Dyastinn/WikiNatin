using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Files;

// Receives a picture from the editor (editor-images.js) or an attachment (attachments.js), and answers with its address. ?item=5 is the page being edited.
// For a new page, ?space=1 is where it goes, or &section=2 in it.
public class AddModel(
    RequireAccessHandler requireAccess,
    GetUploadLimitsHandler getLimits,
    StoreFileHandler storeFile,
    IStringLocalizer text) : PageModel
{
    [BindProperty]
    public IFormFile? Upload { get; set; }

    // Only for scripts. There is nothing to see.
    public IActionResult OnGet() => NotFound();

    public async Task<IActionResult> OnPostAsync(long? item, long? space, long? section, CancellationToken cancellationToken)
    {
        if (Upload is null || (item is null && space is null))
        {
            return BadRequest();
        }

        var userId = User.GetUserId()!.Value;
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(
                userId, item is null ? AccessPlace.ForNew(space!.Value, section) : AccessPlace.ForNode(item.Value), AccessLevel.Edit),
            cancellationToken);
        if ((place.Kind == NodeKind.Page) != item.HasValue)
        {
            return NotFound();
        }

        var limits = await getLimits.HandleAsync(cancellationToken);
        await using var content = Upload.OpenReadStream();
        var result = await storeFile.HandleAsync(
            new StoreFileCommand(userId, Upload.FileName, content, limits), cancellationToken);
        return result.Status == StoreFileStatus.Stored
            ? new JsonResult(new
            {
                id = result.FileId,
                url = Url.Page("/Files/Download/Download", new { id = result.FileId }),
                name = FileName.Clean(Upload.FileName),
            })
            : new JsonResult(new { error = UploadErrors.Get(text, result.Status, limits) }) { StatusCode = StatusCodes.Status400BadRequest };
    }
}
