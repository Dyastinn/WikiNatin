using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Files;

public class AttachModel(
    RequireAccessHandler requireAccess,
    AttachFileHandler attachFile,
    GetUploadLimitsHandler getLimits,
    IStringLocalizer text) : PageModel
{
    [BindProperty]
    public IFormFile? Upload { get; set; }

    public UploadLimits Limits { get; private set; } = null!;

    // The page.
    public PlaceDetails Place { get; private set; } = null!;

    public string? Error { get; private set; }

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        Place = await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNode(id), AccessLevel.Edit), cancellationToken);
        Limits = await getLimits.HandleAsync(cancellationToken);
        return Place.Kind == NodeKind.Page ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (Upload is null)
        {
            Error = text["Files.Choose"];
            return await OnGetAsync(id, cancellationToken);
        }

        await using var content = Upload.OpenReadStream();
        var result = await attachFile.HandleAsync(
            new AttachFileCommand(id, UserId, Upload.FileName, content), cancellationToken);
        if (result == AttachFileResult.Attached)
        {
            this.ShowMessage("Files.Attached");
            return RedirectToPage("/Pages/View/View", null, new { id }, "attachments");
        }

        Limits = await getLimits.HandleAsync(cancellationToken);
        Error = result switch
        {
            AttachFileResult.Empty => text["Files.Empty"],
            AttachFileResult.TooBig => text["Files.TooBig", Limits.MaxMegabytes],
            AttachFileResult.TypeNotAllowed => text["Files.TypeNotAllowed"],
            AttachFileResult.TooManyPixels => text["Files.TooManyPixels"],
            AttachFileResult.AnimatedNotAllowed => text["Files.Animated"],
            AttachFileResult.TooManyFiles => text["Files.TooMany", Limits.MaxFiles],
            _ => text["Files.WrongContent"],
        };
        return await OnGetAsync(id, cancellationToken);
    }
}
