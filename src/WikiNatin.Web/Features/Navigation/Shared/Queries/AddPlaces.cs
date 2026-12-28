using WikiNatin.Data;

namespace WikiNatin.Web.Features.Navigation;

// A section or page that another handler found, before the names of what it is in are known.
public record FoundItem(
    long Id, NodeKind Kind, string Title, bool IsPrivate, string SpaceName, LastEdit? LastEdit = null);

public record AddPlacesQuery(IReadOnlyList<FoundItem> Items);

public class AddPlacesHandler(ListAboveHandler listAbove)
{
    // The same items in the same order, each with the names of the space and sections it is in. Checks nothing: whoever
    // found the items already left out what the user can't view.
    public async Task<IReadOnlyList<ListedItem>> HandleAsync(AddPlacesQuery query, CancellationToken cancellationToken)
    {
        var sections = await listAbove.HandleAsync(
            new ListAboveQuery([.. query.Items.Select(item => item.Id)]), cancellationToken);

        return [.. query.Items.Select(item => new ListedItem(
            item.Id, item.Kind, item.Title, item.IsPrivate, [item.SpaceName, .. sections[item.Id]], item.LastEdit))];
    }
}
