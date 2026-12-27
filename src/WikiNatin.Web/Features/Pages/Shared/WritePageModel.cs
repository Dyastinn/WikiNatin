using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Tags;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Pages;

// A page with the editor: New and Edit. The text is kept as a draft while someone writes.
public abstract class WritePageModel(
    SaveDraftHandler saveDraft,
    DeleteDraftHandler deleteDraft,
    FindNewFilesHandler findNewFiles,
    GetUploadLimitsHandler getLimits,
    IStringLocalizer text) : PageModel
{
    [BindProperty]
    public PageForm Form { get; set; } = new();

    // Attachments to add: uploaded, and not saved with a page yet.
    [BindProperty]
    public List<long> NewFileIds { get; set; } = [];

    // All tags the page will have.
    [BindProperty]
    public List<string?> TagNames { get; set; } = [];

    public IReadOnlyList<NewFile> NewFiles { get; private set; } = [];

    public UploadLimits Limits { get; private set; } = null!;

    // Set when the form shows a draft.
    public DateTimeOffset? DraftSavedAt { get; private set; }

    protected long UserId => User.GetUserId();

    protected void ShowDraft(DraftDetails draft)
    {
        Form = new PageForm { Title = draft.Title, Html = draft.Html };
        NewFileIds = [.. draft.FileIds];
        TagNames = [.. draft.TagNames];
        DraftSavedAt = draft.UpdatedAt;
    }

    // What both forms show about files.
    protected async Task LoadFilesAsync(CancellationToken cancellationToken)
    {
        NewFiles = await findNewFiles.HandleAsync(new FindNewFilesQuery(UserId, NewFileIds), cancellationToken);
        Limits = await getLimits.HandleAsync(cancellationToken);
    }

    // The answer to page-form.js, which sends the text while someone writes.
    protected async Task<IActionResult> SaveDraftAsync(DraftPlace place, int revisionNumber, CancellationToken cancellationToken)
    {
        if (!PageForm.IsValidDraft(ModelState, Form.Title))
        {
            return BadRequest();
        }

        var result = await saveDraft.HandleAsync(
            new SaveDraftCommand(UserId, place, revisionNumber, Form.Title, Form.Html, NewFileIds, TagNames), cancellationToken);
        return result switch
        {
            SaveDraftResult.Saved => new NoContentResult(),
            SaveDraftResult.ContentRefused => BadRequest(),
            _ => NotFound(),
        };
    }

    protected Task DeleteDraftAsync(DraftPlace place) => deleteDraft.HandleAsync(new DeleteDraftCommand(UserId, place));

    // Call LoadFilesAsync first, for the number of files.
    protected void AddTooManyFilesError() => ModelState.AddModelError("Form.Html", text["Files.TooMany", Limits.MaxFiles]);

    protected void AddTagsError() => ModelState.AddModelError(
        "Form.Html", text["Tags.Refused", ReadTagNamesHandler.MaxOnPage, ReadTagNamesHandler.MaxLength]);

    protected void AddContentError() => ModelState.AddModelError("Form.Html", text["Pages.ContentRefused"]);
}
