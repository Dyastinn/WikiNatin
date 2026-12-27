using WikiNatin.Data;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// Where an item can go. Without a space or section, it starts where the item is now.
public record GetPlaceChoiceQuery(
    long UserId, ItemDetails Item, bool IsChoosingSpace, long? SpaceId, long? SectionId, int Page);

// One level at a time: the spaces, or what is in a space or section. So it also works with thousands of sections.
// Space is null while choosing one. Path is the open section and those above it. Level is what the user can do there.
public record PlaceChoice(
    ItemDetails Item,
    PagedList<PathSection> Places,
    SpaceChoice? Space = null,
    long? SectionId = null,
    IReadOnlyList<PathSection>? Path = null,
    AccessLevel Level = AccessLevel.None)
{
    // The item is already here.
    public bool IsThere => Space is not null && Item.SpaceId == Space.Id && Item.SectionId == SectionId;

    // For the address. Without a section, the space has to be in it, unless it is the item's own.
    public long? SpaceInUrl => Space is null || SectionId is not null || Space.Id == Item.SpaceId ? null : Space.Id;
}

public class GetPlaceChoiceHandler(
    ListSpaceChoicesHandler listSpaces,
    ListPlacesHandler listPlaces,
    GetItemHandler getItem,
    GetPathHandler getPath,
    CheckPlaceHandler checkPlace,
    GetPlaceHandler getPlace)
{
    // Null when the place doesn't exist, is hidden from the user, or is inside the item itself.
    public async Task<PlaceChoice?> HandleAsync(GetPlaceChoiceQuery query, CancellationToken cancellationToken)
    {
        var (userId, item) = (query.UserId, query.Item);
        if (query.IsChoosingSpace)
        {
            var spaces = await listSpaces.HandleAsync(new ListSpaceChoicesQuery(userId, null, query.Page), cancellationToken);
            return new PlaceChoice(item, new PagedList<PathSection>(
                [.. spaces.Items.Select(choice => new PathSection(choice.Id, choice.Name, true))], spaces.Page, spaces.HasMore));
        }

        // What is above something the user can open may be named, also when they can't view it (D13).
        var section = query.SectionId is null
            ? null
            : await getItem.HandleAsync(new GetItemQuery(query.SectionId.Value, userId), cancellationToken);
        var spaceId = section?.SpaceId ?? query.SpaceId ?? item.SpaceId;
        var space = spaceId == item.SpaceId
            ? new SpaceChoice(item.SpaceId, item.SpaceName)
            : (await listSpaces.HandleAsync(new ListSpaceChoicesQuery(userId, spaceId), cancellationToken)).Items.SingleOrDefault();
        var path = await getPath.HandleAsync(new GetPathQuery(query.SectionId, userId), cancellationToken);
        if (space is null
            || section is null != query.SectionId is null
            || path.Any(above => above.Id == item.Id)
            || !await checkPlace.HandleAsync(new CheckPlaceQuery(spaceId, query.SectionId), cancellationToken))
        {
            return null;
        }

        var place = await getPlace.HandleAsync(
            new GetPlaceQuery(userId, AccessPlace.ForNew(spaceId, query.SectionId)), cancellationToken);
        var places = await listPlaces.HandleAsync(
            new ListPlacesQuery(spaceId, query.SectionId, item.Id, userId, query.Page), cancellationToken);
        return new PlaceChoice(item, places, space, query.SectionId, path, place?.Level ?? AccessLevel.None);
    }
}
