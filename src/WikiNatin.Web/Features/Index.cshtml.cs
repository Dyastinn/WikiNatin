using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Shortcuts;
using WikiNatin.Web.Features.Spaces;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features;

public class IndexModel(
    DatabaseStatus database,
    ListSpacesHandler listSpaces,
    ListSharedHandler listShared,
    ListFavoritesHandler listFavorites,
    ListRecentHandler listRecent) : PageModel
{
    // In the address as ?p=2, because Razor Pages uses the name "page" itself.
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // The page of the second list, as ?s=2.
    [BindProperty(SupportsGet = true, Name = "s")]
    public int SharedPageNumber { get; set; } = 1;

    // The page of the favorites, as ?f=2.
    [BindProperty(SupportsGet = true, Name = "f")]
    public int FavoritesPageNumber { get; set; } = 1;

    // Null when the database is not ready.
    public PagedList<SpaceCard>? List { get; private set; }

    // What the user can open inside something they can't open.
    public PagedList<SharedItem> Shared { get; private set; } = null!;

    public PagedList<SharedItem> Favorites { get; private set; } = null!;

    // The pages the user opened last.
    public IReadOnlyList<SharedItem> Recent { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        if (await database.IsReadyAsync(cancellationToken))
        {
            var userId = User.GetUserId()!.Value;
            List = await listSpaces.HandleAsync(new ListSpacesQuery(userId, PageNumber), cancellationToken);
            Shared = await listShared.HandleAsync(new ListSharedQuery(userId, SharedPageNumber), cancellationToken);
            Favorites = await listFavorites.HandleAsync(new ListFavoritesQuery(userId, FavoritesPageNumber), cancellationToken);
            Recent = await listRecent.HandleAsync(new ListRecentQuery(userId), cancellationToken);
        }
    }
}
