using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Spaces;

// Only who can create spaces can open this page (Program.cs).
public class NewModel(CreateSpaceHandler createSpace, GetUploadLimitsHandler getLimits, IStringLocalizer text) : PageModel
{
    [BindProperty]
    public SpaceForm Form { get; set; } = new();

    public PictureField Picture { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        Picture = new PictureField(await getLimits.HandleAsync(cancellationToken));
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await OnGetAsync(cancellationToken);
        }

        await using var content = Form.Picture?.OpenReadStream();
        var result = await createSpace.HandleAsync(
            new CreateSpaceCommand(
                Form.Name!,
                Form.Description,
                User.GetUserId()!.Value,
                content is null ? null : new NewPicture(Form.Picture!.FileName, content)),
            cancellationToken);
        if (result.PictureProblem is not null)
        {
            await OnGetAsync(cancellationToken);
            ModelState.AddModelError("Form.Picture", UploadErrors.Get(text, result.PictureProblem.Value, Picture.Limits));
            return Page();
        }

        if (result.Id is null)
        {
            return Forbid();
        }

        if (result.ManagedBy is null)
        {
            this.ShowMessage("Spaces.Created");
        }
        else
        {
            this.ShowMessage("Spaces.CreatedForRole", result.ManagedBy);
        }

        return RedirectToPage("/Spaces/View/View", new { id = result.Id });
    }
}
