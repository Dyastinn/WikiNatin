using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Spaces;

public class EditModel(
    RequireAccessHandler requireAccess,
    GetSpaceHandler getSpace,
    EditSpaceHandler editSpace,
    GetUploadLimitsHandler getLimits,
    IStringLocalizer text) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public SpaceForm Form { get; set; } = new();

    public PictureField Picture { get; private set; } = null!;

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var space = await LoadAsync(cancellationToken);
        if (space is null)
        {
            return NotFound();
        }

        Form = new SpaceForm { Name = space.Name, Description = space.Description };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await LoadAsync(cancellationToken) is null ? NotFound() : Page();
        }

        await using var content = Form.Picture?.OpenReadStream();
        var result = await editSpace.HandleAsync(
            new EditSpaceCommand(
                Id,
                Form.Name!,
                Form.Description,
                UserId,
                content is null ? null : new NewPicture(Form.Picture!.FileName, content),
                Form.RemovePicture),
            cancellationToken);
        if (result.PictureProblem is not null && await LoadAsync(cancellationToken) is not null)
        {
            ModelState.AddModelError("Form.Picture", UploadErrors.Get(text, result.PictureProblem.Value, Picture.Limits));
            return Page();
        }

        if (result.Id is null)
        {
            return NotFound();
        }

        this.ShowMessage("Spaces.Saved");
        return RedirectToPage("/Spaces/View/View", new { id = Id });
    }

    // What the form shows besides the fields. Null when the space is gone.
    private async Task<SpaceSummary?> LoadAsync(CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForSpace(Id), AccessLevel.Edit), cancellationToken);
        var space = await getSpace.HandleAsync(new GetSpaceQuery(Id, UserId), cancellationToken);
        Picture = new PictureField(await getLimits.HandleAsync(cancellationToken), space?.PictureId);
        return space;
    }
}
