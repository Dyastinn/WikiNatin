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

        await addComment.HandleAsync(new AddCommentCommand(id, UserId, Form.Text!), cancellationToken);
        this.ShowMessage("Comments.Added");
        return RedirectToPage("/Pages/View/View", null, new { id }, "comments");
    }
}
