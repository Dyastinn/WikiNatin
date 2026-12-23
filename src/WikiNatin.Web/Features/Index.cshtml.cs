using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Shortcuts;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features;

// What someone comes back to: their favorites, what they opened last, and what is shared with them. The spaces have a page
// of their own (Spaces/List).
public class IndexModel(
    DatabaseStatus database,
    ListSharedHandler listShared,
    ListFavoritesHandler listFavorites,
    ListRecentHandler listRecent) : PageModel
{
    // The page of what is shared, as ?s=2.
    [BindProperty(SupportsGet = true, Name = "s")]
    public int SharedPageNumber { get; set; } = 1;

    // The page of the favorites, as ?f=2.
    [BindProperty(SupportsGet = true, Name = "f")]
    public int FavoritesPageNumber { get; set; } = 1;

    // If the database is. Without it, there is nothing else to show.
    public bool IsReady { get; private set; }

    // What the user can open inside something they can't open.
    public PagedList<SharedItem> Shared { get; private set; } = null!;

    public PagedList<SharedItem> Favorites { get; private set; } = null!;

    // The pages the user opened last.
    public IReadOnlyList<SharedItem> Recent { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        IsReady = await database.IsReadyAsync(cancellationToken);
        if (IsReady)
        {
            var userId = User.GetUserId()!.Value;
            Shared = await listShared.HandleAsync(new ListSharedQuery(userId, SharedPageNumber), cancellationToken);
            Favorites = await listFavorites.HandleAsync(new ListFavoritesQuery(userId, FavoritesPageNumber), cancellationToken);
            Recent = await listRecent.HandleAsync(new ListRecentQuery(userId), cancellationToken);
        }
    }
}
