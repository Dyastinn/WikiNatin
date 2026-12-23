using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Comments;

// The comments under a page, with the form to add one (_CommentList.cshtml). UserId is who is looking: they can delete
// their own, and with CanManage all of them.
public record CommentList(long PageId, PagedList<CommentSummary> Comments, long UserId, bool CanManage)
{
    // Empty. It gives the field its name and its rules.
    public CommentForm Form { get; } = new();

    public bool CanDelete(CommentSummary comment) => CanManage || comment.Author.Id == UserId;
}
