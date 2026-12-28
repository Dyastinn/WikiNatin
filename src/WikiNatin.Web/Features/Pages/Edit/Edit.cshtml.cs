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
    IStringLocalizer text)
    : WritePageModel(saveDraft, deleteDraft, findNewFiles, getLimits, text)
{
    // The revision the person started from, sent back with the form to notice other people's saves.
    [BindProperty]
    public int RevisionNumber { get; set; }

    // Attachments to take off the page.
    [BindProperty]
    public List<long> RemovedFileIds { get; set; } = [];

    public IReadOnlyList<FileSummary> Files { get; private set; } = [];

    public PageDetails Current { get; private set; } = null!;

    public bool HasConflict { get; private set; }

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var result = await ShowAsync(id, cancellationToken);
        if (Current is not null)
        {
            Form = new PageForm { Title = Current.Title, Html = Current.Html };
            RevisionNumber = Current.RevisionNumber;
            var tags = await listTags.HandleAsync(new ListPageTagsQuery([id], UserId), cancellationToken);
            TagNames = [.. tags[id].Select(tag => tag.Name)];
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
                await DeleteDraftAsync(DraftPlace.ForPage(id));
                this.ShowMessage("Pages.Saved");
                return RedirectToPage("/Pages/View/View", new { id });
            case EditPageResult.TooManyFiles:
                await ShowAsync(id, cancellationToken);
                AddTooManyFilesError();
                return Page();
            case EditPageResult.TagsRefused:
                AddTagsError();
                return await ShowAsync(id, cancellationToken);
            case EditPageResult.ContentRefused:
                AddContentError();
                return await ShowAsync(id, cancellationToken);
            case EditPageResult.Conflict:
                return await ShowConflictAsync(id, cancellationToken);
            default:
                return NotFound();
        }
    }

    // Sent by page-form.js while someone writes.
    public Task<IActionResult> OnPostDraftAsync(long id, CancellationToken cancellationToken) =>
        SaveDraftAsync(DraftPlace.ForPage(id), RevisionNumber, cancellationToken);

    public async Task<IActionResult> OnPostDeleteDraftAsync(long id)
    {
        await DeleteDraftAsync(DraftPlace.ForPage(id));
        this.ShowMessage("Pages.DraftDeleted");
        return RedirectToPage(new { id });
    }

    private async Task ShowDraftAsync(long id, CancellationToken cancellationToken)
    {
        var draft = await getDraft.HandleAsync(new GetDraftQuery(UserId, DraftPlace.ForPage(id)), cancellationToken);
        if (draft is not null)
        {
            ShowDraft(draft);
            HasConflict = draft.RevisionNumber < Current.RevisionNumber;
            await LoadFilesAsync(cancellationToken);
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
        await LoadFilesAsync(cancellationToken);
        return Page();
    }
}
