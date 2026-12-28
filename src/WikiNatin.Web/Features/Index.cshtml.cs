using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Shortcuts;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features;

// What an Admin pinned for everyone, what someone comes back to (their drafts, favorites and what they opened last), what is
// new, and what is shared with them. The spaces have a page of their own (Spaces/List).
public class IndexModel(
    DatabaseStatus database,
    ListSharedHandler listShared,
    ListFavoritesHandler listFavorites,
    ListRecentHandler listRecent,
    ListPinnedHandler listPinned,
    ListDraftsHandler listDrafts,
    ListUpdatedHandler listUpdated) : PageModel
{
    // The page of what is shared, as ?s=2.
    [BindProperty(SupportsGet = true, Name = "s")]
    public int SharedPageNumber { get; set; } = 1;

    // The page of the favorites, as ?f=2.
    [BindProperty(SupportsGet = true, Name = "f")]
    public int FavoritesPageNumber { get; set; } = 1;

    // The page of the drafts, as ?d=2.
    [BindProperty(SupportsGet = true, Name = "d")]
    public int DraftsPageNumber { get; set; } = 1;

    // If the database is. Without it, there is nothing else to show.
    public bool IsReady { get; private set; }

    // What the user can open inside something they can't open.
    public PagedList<ListedItem> Shared { get; private set; } = null!;

    public PagedList<ListedItem> Favorites { get; private set; } = null!;

    // The pages the user opened last.
    public IReadOnlyList<ListedItem> Recent { get; private set; } = [];

    public IReadOnlyList<ListedItem> Pinned { get; private set; } = [];

    public PagedList<DraftSummary> Drafts { get; private set; } = null!;

    // The pages that anyone saved last.
    public IReadOnlyList<ListedItem> Updated { get; private set; } = [];

    public bool IsEmpty => Pinned.Count + Drafts.Items.Count + Favorites.Items.Count + Recent.Count + Updated.Count == 0;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        IsReady = await database.IsReadyAsync(cancellationToken);
        if (IsReady)
        {
            var userId = User.GetUserId();
            Shared = await listShared.HandleAsync(new ListSharedQuery(userId, SharedPageNumber), cancellationToken);
            Favorites = await listFavorites.HandleAsync(new ListFavoritesQuery(userId, FavoritesPageNumber), cancellationToken);
            Pinned = await listPinned.HandleAsync(new ListPinnedQuery(userId), cancellationToken);
            Drafts = await listDrafts.HandleAsync(new ListDraftsQuery(userId, DraftsPageNumber), cancellationToken);
            Updated = await listUpdated.HandleAsync(new ListUpdatedQuery(userId), cancellationToken);
            Recent = await listRecent.HandleAsync(new ListRecentQuery(userId), cancellationToken);
        }
    }
}
