using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Comments;

public class AddModel(RequireAccessHandler requireAccess, AddCommentHandler addComment) : PageModel
{
    [BindProperty]
    public CommentForm Form { get; set; } = new();

    // The comment to answer, as ?reply=5.
    [BindProperty(SupportsGet = true, Name = "reply")]
    public long? ReplyToId { get; set; }

    // The page of the comments that was open, as ?c=2.
    [BindProperty(SupportsGet = true, Name = "c")]
    public int? CommentsPageNumber { get; set; }

    public long PageId { get; private set; }

    public string PageTitle { get; private set; } = "";

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNode(id), AccessLevel.View), cancellationToken);
        if (place.Kind != NodeKind.Page)
        {
            return NotFound();
        }

        PageId = id;
        PageTitle = place.Name;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await OnGetAsync(id, cancellationToken);
        }

        await addComment.HandleAsync(new AddCommentCommand(id, UserId, Form.Text!, ReplyToId), cancellationToken);
        this.ShowMessage(ReplyToId is null ? "Comments.Added" : "Comments.ReplyAdded");
        return ReplyToId is null
            ? RedirectToPage("/Pages/View/View", null, new { id }, "comments")
            : RedirectToPage("/Pages/View/View", null, new { id, c = CommentsPageNumber > 1 ? CommentsPageNumber : null }, $"comment-{ReplyToId}");
    }
}
