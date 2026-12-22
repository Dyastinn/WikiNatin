using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Spaces;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Pages;

public class NewModel(
    GetSpaceHandler getSpace,
    GetSectionHandler getSection,
    CreatePageHandler createPage,
    IStringLocalizer text) : PageModel
{
    // The section to create it in, as ?section=5. Without it, the top level of the space.
    [BindProperty(SupportsGet = true, Name = "section")]
    public long? SectionId { get; set; }

    // The item to put it below, as ?below=7. Without it, the end.
    [BindProperty(SupportsGet = true, Name = "below")]
    public long? BelowId { get; set; }

    [BindProperty]
    public PageForm Form { get; set; } = new();

    public SpaceSummary Space { get; private set; } = null!;

    public SectionDetails? Section { get; private set; }

    public async Task<IActionResult> OnGetAsync(long spaceId, CancellationToken cancellationToken) =>
        await ShowAsync(spaceId, cancellationToken);

    public async Task<IActionResult> OnPostAsync(long spaceId, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await ShowAsync(spaceId, cancellationToken);
        }

        var result = await createPage.HandleAsync(
            new CreatePageCommand(spaceId, Form.Title!, Form.Html, User.GetUserId(), SectionId, BelowId), cancellationToken);

        switch (result.Status)
        {
            case CreatePageStatus.Created:
                this.ShowMessage("Pages.Created");
                return RedirectToPage("/Pages/View/View", new { id = result.PageId });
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

        if (SectionId is not null)
        {
            Section = await getSection.HandleAsync(new GetSectionQuery(SectionId.Value), cancellationToken);
            if (Section?.SpaceId != spaceId)
            {
                return NotFound();
            }
        }

        Space = space;
        return Page();
    }
}
