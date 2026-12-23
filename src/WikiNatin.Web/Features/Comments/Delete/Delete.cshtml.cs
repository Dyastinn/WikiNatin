using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Comments;

public class DeleteModel(GetCommentHandler getComment, DeleteCommentHandler deleteComment) : PageModel
{
    public CommentDetails Comment { get; private set; } = null!;

    private long UserId => User.GetUserId()!.Value;

    public async Task OnGetAsync(long id, CancellationToken cancellationToken) =>
        Comment = await getComment.HandleAsync(new GetCommentQuery(id, UserId), cancellationToken);

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        var page = await deleteComment.HandleAsync(new DeleteCommentCommand(id, UserId), cancellationToken);
        this.ShowMessage("Comments.Deleted");
        return RedirectToPage("/Pages/View/View", null, new { id = page }, "comments");
    }
}
