using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Spaces;

namespace WikiNatin.Web.Features.Pages;

public class NewModel(
    GetSpaceHandler getSpace, CreatePageHandler createPage, IStringLocalizer<UiText> text) : PageModel
{
    [BindProperty]
    public PageForm Form { get; set; } = new();

    public SpaceSummary Space { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long spaceId, CancellationToken cancellationToken) =>
        await ShowAsync(spaceId, cancellationToken);

    public async Task<IActionResult> OnPostAsync(long spaceId, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await ShowAsync(spaceId, cancellationToken);
        }

        var result = await createPage.HandleAsync(
            new CreatePageCommand(spaceId, Form.Title!, Form.Html), cancellationToken);

        switch (result.Status)
        {
            case CreatePageStatus.Created:
                return RedirectToPage("View", new { id = result.PageId });
            case CreatePageStatus.ContentRefused:
                ModelState.AddModelError("Form.Html", text["Pages.ContentRefused"]);
                return await ShowAsync(spaceId, cancellationToken);
            default:
                return NotFound();
        }
    }

    private async Task<IActionResult> ShowAsync(long spaceId, CancellationToken cancellationToken)
    {
        var space = await getSpace.HandleAsync(new GetSpaceQuery(spaceId), cancellationToken);
        if (space is null)
        {
            return NotFound();
        }

        Space = space;
        return Page();
    }
}
