using WikiNatin.Data;

namespace WikiNatin.Web.Features.Permissions;

// Every handler that changes something calls this first, and so do the pages with the forms.
public record RequireAccessQuery(long UserId, AccessPlace Place, AccessLevel Level);

public class RequireAccessHandler(GetPlaceHandler getPlace)
{
    // Ends the request when the user can't do this. Otherwise, returns the place.
    public async Task<PlaceDetails> HandleAsync(RequireAccessQuery query, CancellationToken cancellationToken)
    {
        var place = await getPlace.HandleAsync(new GetPlaceQuery(query.UserId, query.Place), cancellationToken)
            ?? throw new NoAccessException(canView: false);
        return place.Level >= query.Level ? place : throw new NoAccessException(canView: true);
    }
}
