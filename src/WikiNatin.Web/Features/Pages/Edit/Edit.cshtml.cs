using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Pages;

public class EditModel(
    RequireAccessHandler requireAccess,
    GetPageHandler getPage,
    EditPageHandler editPage,
    GetDraftHandler getDraft,
    SaveDraftHandler saveDraft,
    DeleteDraftHandler deleteDraft,
    IStringLocalizer text) : PageModel
{
    [BindProperty]
    public PageForm Form { get; set; } = new();

    // The revision the person started from, sent back with the form to notice other people's saves.
    [BindProperty]
    public int RevisionNumber { get; set; }

    public PageDetails Current { get; private set; } = null!;

    public bool HasConflict { get; private set; }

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
            new EditPageCommand(id, RevisionNumber, Form.Title!, Form.Html, UserId), cancellationToken);

        switch (result)
        {
            case EditPageResult.Saved:
                await deleteDraft.HandleAsync(new DeleteDraftCommand(UserId, DraftPlace.ForPage(id)));
                this.ShowMessage("Pages.Saved");
                return RedirectToPage("/Pages/View/View", new { id });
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
            new SaveDraftCommand(UserId, DraftPlace.ForPage(id), RevisionNumber, Form.Title, Form.Html), cancellationToken);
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
            DraftSavedAt = draft.UpdatedAt;
            HasConflict = draft.RevisionNumber < Current.RevisionNumber;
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
        return Page();
    }
}
