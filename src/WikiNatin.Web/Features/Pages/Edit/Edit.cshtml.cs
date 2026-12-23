using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Tags;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Pages;

public class EditModel(
    RequireAccessHandler requireAccess,
    GetPageHandler getPage,
    EditPageHandler editPage,
    GetDraftHandler getDraft,
    SaveDraftHandler saveDraft,
    DeleteDraftHandler deleteDraft,
    ListFilesHandler listFiles,
    FindNewFilesHandler findNewFiles,
    GetUploadLimitsHandler getLimits,
    ListPageTagsHandler listTags,
    IStringLocalizer text) : PageModel
{
    [BindProperty]
    public PageForm Form { get; set; } = new();

    // The revision the person started from, sent back with the form to notice other people's saves.
    [BindProperty]
    public int RevisionNumber { get; set; }

    // Attachments to add: uploaded, and not saved with a page yet.
    [BindProperty]
    public List<long> NewFileIds { get; set; } = [];

    // All tags the page will have.
    [BindProperty]
    public List<string?> TagNames { get; set; } = [];

    public IReadOnlyList<NewFile> NewFiles { get; private set; } = [];

    // Attachments to take off the page.
    [BindProperty]
    public List<long> RemovedFileIds { get; set; } = [];

    public IReadOnlyList<FileSummary> Files { get; private set; } = [];

    public PageDetails Current { get; private set; } = null!;

    public bool HasConflict { get; private set; }

    public UploadLimits Limits { get; private set; } = null!;

    // Set when the form shows a draft.
    public DateTimeOffset? DraftSavedAt { get; private set; }

    // Every page needs signing in, so there always is one.
    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var result = await ShowAsync(id, cancellationToken);
        if (Current is not null)
        {
            Form = new PageForm { Title = Current.Title, Html = Current.Html };
            RevisionNumber = Current.RevisionNumber;
            TagNames = [.. (await listTags.HandleAsync(new ListPageTagsQuery([id], UserId), cancellationToken))[id].Select(tag => tag.Name)];
            await ShowDraftAsync(id, cancellationToken);
        }

        return result;
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await ShowAsync(id, cancellationToken);
        }

        var result = await editPage.HandleAsync(
            new EditPageCommand(id, RevisionNumber, Form.Title!, Form.Html, UserId, NewFileIds, RemovedFileIds, TagNames), cancellationToken);

        switch (result)
        {
            case EditPageResult.Saved:
                await deleteDraft.HandleAsync(new DeleteDraftCommand(UserId, DraftPlace.ForPage(id)));
                this.ShowMessage("Pages.Saved");
                return RedirectToPage("/Pages/View/View", new { id });
            case EditPageResult.TooManyFiles:
                await ShowAsync(id, cancellationToken);
                ModelState.AddModelError("Form.Html", text["Files.TooMany", Limits.MaxFiles]);
                return Page();
            case EditPageResult.TagsRefused:
                ModelState.AddModelError(
                    "Form.Html", text["Tags.Refused", ReadTagNamesHandler.MaxOnPage, ReadTagNamesHandler.MaxLength]);
                return await ShowAsync(id, cancellationToken);
            case EditPageResult.ContentRefused:
                ModelState.AddModelError("Form.Html", text["Pages.ContentRefused"]);
                return await ShowAsync(id, cancellationToken);
            case EditPageResult.Conflict:
                return await ShowConflictAsync(id, cancellationToken);
            default:
                return NotFound();
        }
    }

    // Sent by page-form.js while someone writes.
    public async Task<IActionResult> OnPostDraftAsync(long id, CancellationToken cancellationToken)
    {
        if (!PageForm.IsValidDraft(ModelState, Form.Title))
        {
            return BadRequest();
        }

        var result = await saveDraft.HandleAsync(
            new SaveDraftCommand(UserId, DraftPlace.ForPage(id), RevisionNumber, Form.Title, Form.Html, NewFileIds, TagNames), cancellationToken);
        return result switch
        {
            SaveDraftResult.Saved => new NoContentResult(),
            SaveDraftResult.ContentRefused => BadRequest(),
            _ => NotFound(),
        };
    }

    public async Task<IActionResult> OnPostDeleteDraftAsync(long id)
    {
        await deleteDraft.HandleAsync(new DeleteDraftCommand(UserId, DraftPlace.ForPage(id)));
        this.ShowMessage("Pages.DraftDeleted");
        return RedirectToPage(new { id });
    }

    private async Task ShowDraftAsync(long id, CancellationToken cancellationToken)
    {
        var draft = await getDraft.HandleAsync(new GetDraftQuery(UserId, DraftPlace.ForPage(id)), cancellationToken);
        if (draft is not null)
        {
            Form = new PageForm { Title = draft.Title, Html = draft.Html };
            TagNames = [.. draft.TagNames];
            DraftSavedAt = draft.UpdatedAt;
            HasConflict = draft.RevisionNumber < Current.RevisionNumber;
            NewFiles = await findNewFiles.HandleAsync(new FindNewFilesQuery(UserId, draft.FileIds), cancellationToken);
        }
    }

    // Keeps the person's text. They have now been told, so saving again replaces the newest revision.
    private async Task<IActionResult> ShowConflictAsync(long id, CancellationToken cancellationToken)
    {
        var result = await ShowAsync(id, cancellationToken);
        if (Current is not null)
        {
            HasConflict = true;
            RevisionNumber = Current.RevisionNumber;
            ModelState.Remove(nameof(RevisionNumber)); // Otherwise the form shows the old number again.
        }

        return result;
    }

    private async Task<IActionResult> ShowAsync(long id, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNode(id), AccessLevel.Edit), cancellationToken);
        var current = await getPage.HandleAsync(new GetPageQuery(id, UserId), cancellationToken);
        if (current is null)
        {
            return NotFound();
        }

        Current = current;
        Files = await listFiles.HandleAsync(new ListFilesQuery(id, UserId), cancellationToken);
        NewFiles = await findNewFiles.HandleAsync(new FindNewFilesQuery(UserId, NewFileIds), cancellationToken);
        Limits = await getLimits.HandleAsync(cancellationToken);
        return Page();
    }
}
