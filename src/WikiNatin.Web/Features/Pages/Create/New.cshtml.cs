using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Tags;
using WikiNatin.Web.Features.Templates;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Pages;

public class NewModel(
    RequireAccessHandler requireAccess,
    CreatePageHandler createPage,
    GetDraftHandler getDraft,
    SaveDraftHandler saveDraft,
    DeleteDraftHandler deleteDraft,
    ListTemplatesHandler listTemplates,
    GetTemplateHandler getTemplate,
    FindNewFilesHandler findNewFiles,
    GetUploadLimitsHandler getLimits,
    IStringLocalizer text) : PageModel
{
    // The section to create it in, as ?section=5. Without it, the top level of the space.
    [BindProperty(SupportsGet = true, Name = "section")]
    public long? SectionId { get; set; }

    // The item to put it below, as ?below=7. Without it, the end.
    [BindProperty(SupportsGet = true, Name = "below")]
    public long? BelowId { get; set; }

    // The template to start with, as ?template=3.
    [BindProperty(SupportsGet = true, Name = "template")]
    public long? TemplateId { get; set; }

    [BindProperty]
    public PageForm Form { get; set; } = new();

    // Attachments to add: uploaded, and not saved with a page yet.
    [BindProperty]
    public List<long> NewFileIds { get; set; } = [];

    // All tags the page will have.
    [BindProperty]
    public List<string?> TagNames { get; set; } = [];

    public IReadOnlyList<NewFile> NewFiles { get; private set; } = [];

    // The section or space to create it in.
    public PlaceDetails Place { get; private set; } = null!;

    // Only filled when there is no draft, because choosing one would replace that.
    public IReadOnlyList<TemplateSummary> Templates { get; private set; } = [];

    public UploadLimits Limits { get; private set; } = null!;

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
            NewFileIds = [.. draft.FileIds];
            TagNames = [.. draft.TagNames];
        }
        else
        {
            Templates = await listTemplates.HandleAsync(new ListTemplatesQuery(), cancellationToken);
            Form.Html = TemplateId is null
                ? null
                : await getTemplate.HandleAsync(new GetTemplateQuery(TemplateId.Value), cancellationToken);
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
            new CreatePageCommand(spaceId, Form.Title!, Form.Html, UserId, SectionId, BelowId, NewFileIds, TagNames), cancellationToken);

        switch (result.Status)
        {
            case CreatePageStatus.Created:
                await deleteDraft.HandleAsync(
                    new DeleteDraftCommand(UserId, DraftPlace.ForNewPage(spaceId, SectionId)));
                this.ShowMessage("Pages.Created");
                return RedirectToPage("/Pages/View/View", new { id = result.PageId });
            case CreatePageStatus.TooManyFiles:
                await ShowAsync(spaceId, cancellationToken);
                ModelState.AddModelError("Form.Html", text["Files.TooMany", Limits.MaxFiles]);
                return Page();
            case CreatePageStatus.TagsRefused:
                ModelState.AddModelError(
                    "Form.Html", text["Tags.Refused", ReadTagNamesHandler.MaxOnPage, ReadTagNamesHandler.MaxLength]);
                return await ShowAsync(spaceId, cancellationToken);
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
            new SaveDraftCommand(UserId, DraftPlace.ForNewPage(spaceId, SectionId), 0, Form.Title, Form.Html, NewFileIds, TagNames),
            cancellationToken);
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
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNew(spaceId, SectionId), AccessLevel.Edit), cancellationToken);
        if (place.SpaceId != spaceId || place.Kind == NodeKind.Page)
        {
            return NotFound();
        }

        Place = place;
        NewFiles = await findNewFiles.HandleAsync(new FindNewFilesQuery(UserId, NewFileIds), cancellationToken);
        Limits = await getLimits.HandleAsync(cancellationToken);
        return Page();
    }
}
