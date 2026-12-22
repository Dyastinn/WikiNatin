using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Roles;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Permissions;

// Which roles have access to a space (?space=1), or to a section or page (?item=5). Needs manage on it.
public class AccessModel(
    GetPlaceHandler getPlace,
    ListGrantsHandler listGrants,
    ListGrantsAboveHandler listGrantsAbove,
    ListRoleChoicesHandler listRoles,
    SetGrantsHandler setGrants,
    SetPrivateHandler setPrivate,
    GetPathHandler getPath,
    GetTreeHandler getTree) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "space")]
    public long? SpaceId { get; set; }

    [BindProperty(SupportsGet = true, Name = "item")]
    public long? ItemId { get; set; }

    public PlaceDetails Details { get; private set; } = null!;

    public IReadOnlyList<GrantSummary> Grants { get; private set; } = [];

    public IReadOnlyList<GrantAbove> GrantsAbove { get; private set; } = [];

    // The roles that can still be added.
    public IReadOnlyList<RoleChoice> OtherRoles { get; private set; } = [];

    // The sections above the item.
    public IReadOnlyList<PathSection> Path { get; private set; } = [];

    public TreeLevel Tree { get; private set; } = null!;

    public bool WouldLoseAccess { get; private set; }

    // Every page needs signing in, so there always is one.
    private long UserId => User.GetUserId()!.Value;

    private AccessPlace? Place => (SpaceId, ItemId) switch
    {
        ({ } space, null) => AccessPlace.ForSpace(space),
        (null, { } item) => AccessPlace.ForNode(item),
        _ => null,
    };

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        var details = Place is null
            ? null
            : await getPlace.HandleAsync(new GetPlaceQuery(UserId, Place), cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        if (!details.CanManage)
        {
            return Forbid();
        }

        Details = details;
        Grants = await listGrants.HandleAsync(new ListGrantsQuery(details.Place), cancellationToken);
        var added = Grants.Select(grant => grant.RoleId).ToHashSet();
        OtherRoles = [.. (await listRoles.HandleAsync(cancellationToken))
            .Where(role => role.Name != Role.Admin && !added.Contains(role.Id))];
        GrantsAbove = await listGrantsAbove.HandleAsync(
            new ListGrantsAboveQuery(UserId, details.Place), cancellationToken);
        Path = await getPath.HandleAsync(new GetPathQuery(details.SectionId), cancellationToken);
        Tree = await getTree.HandleAsync(
            new GetTreeQuery(details.SpaceId, [.. Path.Select(section => section.Id)], ItemId, OpenSections.Read(Request)),
            cancellationToken);
        return Page();
    }

    // Both the table and the form that adds a role send this.
    public async Task<IActionResult> OnPostSetAsync(List<LevelChoice> roles, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || roles.Count == 0)
        {
            return BadRequest();
        }

        return Place is null
            ? NotFound()
            : await ShowResultAsync(
                await setGrants.HandleAsync(new SetGrantsCommand(UserId, Place, roles), cancellationToken),
                "Permissions.Saved",
                cancellationToken);
    }

    public async Task<IActionResult> OnPostPrivateAsync(bool isPrivate, CancellationToken cancellationToken) =>
        ItemId is null || SpaceId is not null
            ? NotFound()
            : await ShowResultAsync(
                await setPrivate.HandleAsync(new SetPrivateCommand(UserId, ItemId.Value, isPrivate), cancellationToken),
                isPrivate ? "Permissions.NowPrivate" : "Permissions.NoLongerPrivate",
                cancellationToken);

    private async Task<IActionResult> ShowResultAsync(
        ChangeAccessResult result, string message, CancellationToken cancellationToken)
    {
        switch (result)
        {
            case ChangeAccessResult.Saved:
                this.ShowMessage(message);
                return RedirectToPage(new { space = SpaceId, item = ItemId });
            case ChangeAccessResult.WouldLoseAccess:
                WouldLoseAccess = true;
                return await OnGetAsync(cancellationToken);
            case ChangeAccessResult.Refused:
                return Forbid();
            default:
                return NotFound();
        }
    }
}
