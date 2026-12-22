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
    GetDraftHandler getDraft,
    SaveDraftHandler saveDraft,
    DeleteDraftHandler deleteDraft,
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

    // Set when the form shows a draft.
    public DateTimeOffset? DraftSavedAt { get; private set; }

    // Every page needs signing in, so there always is one.
    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long spaceId, CancellationToken cancellationToken)
    {
        var draft = await getDraft.HandleAsync(
            new GetDraftQuery(UserId, DraftPlace.ForNewPage(spaceId, SectionId)), cancellationToken);
        if (draft is not null)
        {
            Form = new PageForm { Title = draft.Title, Html = draft.Html };
            DraftSavedAt = draft.UpdatedAt;
        }

        return await ShowAsync(spaceId, cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(long spaceId, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await ShowAsync(spaceId, cancellationToken);
        }

        var result = await createPage.HandleAsync(
            new CreatePageCommand(spaceId, Form.Title!, Form.Html, UserId, SectionId, BelowId), cancellationToken);

        switch (result.Status)
        {
            case CreatePageStatus.Created:
                await deleteDraft.HandleAsync(
                    new DeleteDraftCommand(UserId, DraftPlace.ForNewPage(spaceId, SectionId)));
                this.ShowMessage("Pages.Created");
                return RedirectToPage("/Pages/View/View", new { id = result.PageId });
            case CreatePageStatus.ContentRefused:
                ModelState.AddModelError("Form.Html", text["Pages.ContentRefused"]);
                return await ShowAsync(spaceId, cancellationToken);
            default:
                return NotFound();
        }
    }

    // Sent by page-form.js while someone writes.
    public async Task<IActionResult> OnPostDraftAsync(long spaceId, CancellationToken cancellationToken)
    {
        if (!PageForm.IsValidDraft(ModelState, Form.Title))
        {
            return BadRequest();
        }

        var result = await saveDraft.HandleAsync(
            new SaveDraftCommand(UserId, DraftPlace.ForNewPage(spaceId, SectionId), 0, Form.Title, Form.Html), cancellationToken);
        return result switch
        {
            SaveDraftResult.Saved => new NoContentResult(),
            SaveDraftResult.ContentRefused => BadRequest(),
            _ => NotFound(),
        };
    }

    public async Task<IActionResult> OnPostDeleteDraftAsync(long spaceId)
    {
        await deleteDraft.HandleAsync(new DeleteDraftCommand(UserId, DraftPlace.ForNewPage(spaceId, SectionId)));
        this.ShowMessage("Pages.DraftDeleted");
        return RedirectToPage(new { spaceId, section = SectionId, below = BelowId });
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
