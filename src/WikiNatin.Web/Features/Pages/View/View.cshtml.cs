using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Comments;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Search;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Shortcuts;
using WikiNatin.Web.Features.Tags;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Pages;

// The id finds the page. The slug is only there to be read (D6).
public class ViewModel(
    GetPageHandler getPage, GetPathHandler getPath, GetTreeHandler getTree, GetPlaceHandler getPlace,
    CanEditSomewhereHandler canEditSomewhere, ListFilesHandler listFiles, IsFavoriteHandler isFavorite,
    IsPinnedHandler isPinned,
    RecordViewHandler recordView, ListCommentsHandler listComments, RecordOpenedHandler recordOpened,
    ListPageTagsHandler listTags, GetNeighborsHandler getNeighbors)
    : PageModel
{
    // The page of the comments, as ?c=2.
    [BindProperty(SupportsGet = true, Name = "c")]
    public int CommentsPageNumber { get; set; } = 1;

    // Set in the links of search results.
    [BindProperty(SupportsGet = true, Name = "search")]
    public Guid? SearchId { get; set; }

    public PagedList<CommentThread> Comments { get; private set; } = null!;

    public PageDetails Details { get; private set; } = null!;

    // The text to show, and its headings.
    public PageContents Contents { get; private set; } = null!;

    public PageNeighbors Neighbors { get; private set; } = null!;

    // What the signed-in user can do here.
    public PlaceDetails Place { get; private set; } = null!;

    public IReadOnlyList<FileSummary> Files { get; private set; } = [];

    public IReadOnlyList<TagSummary> Tags { get; private set; } = [];

    // If the user has a place to put a copy.
    public bool CanCopy { get; private set; }

    public bool IsFavorite { get; private set; }

    // Only filled in for an Admin, who can change it.
    public bool IsPinned { get; private set; }

    // The sections the page is in.
    public IReadOnlyList<PathSection> Path { get; private set; } = [];

    public TreeLevel Tree { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var details = await getPage.HandleAsync(new GetPageQuery(id, userId), cancellationToken);
        var place = await getPlace.HandleAsync(new GetPlaceQuery(userId, AccessPlace.ForNode(id)), cancellationToken);
        if (details is null || place is null)
        {
            return NotFound();
        }

        // Then to the address without it, because people copy that to share the page.
        if (SearchId is not null)
        {
            await recordOpened.HandleAsync(new RecordOpenedCommand(SearchId.Value, id), cancellationToken);
            return RedirectToPage("/Pages/View/View", new { id, slug = Slug.From(details.Title, "page"), search = (Guid?)null });
        }

        Details = details;
        Contents = PageContents.From(details.Html);
        Place = place;
        Neighbors = await getNeighbors.HandleAsync(new GetNeighborsQuery(id, userId), cancellationToken);
        Files = await listFiles.HandleAsync(new ListFilesQuery(id, userId), cancellationToken);
        Tags = [.. (await listTags.HandleAsync(new ListPageTagsQuery([id], userId), cancellationToken))[id]];
        Comments = await listComments.HandleAsync(new ListCommentsQuery(id, userId, CommentsPageNumber), cancellationToken);
        CanCopy = await canEditSomewhere.HandleAsync(new CanEditSomewhereQuery(userId), cancellationToken);
        IsFavorite = await isFavorite.HandleAsync(new IsFavoriteQuery(userId, id), cancellationToken);
        IsPinned = User.IsAdmin() && await isPinned.HandleAsync(new IsPinnedQuery(id), cancellationToken);
        await recordView.HandleAsync(new RecordViewCommand(userId, id), cancellationToken);
        Path = await getPath.HandleAsync(new GetPathQuery(details.SectionId, userId), cancellationToken);
        Tree = await getTree.HandleAsync(
            new GetTreeQuery(
                details.SpaceId, userId, [.. Path.Select(section => section.Id)], id, OpenSections.Read(Request)), cancellationToken);
        return Page();
    }
}
