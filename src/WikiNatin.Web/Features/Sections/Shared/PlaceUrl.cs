using Microsoft.AspNetCore.Mvc;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Sections;

public static class PlaceUrl
{
    // The address of a space, section or page. Home when there is no place, because the user can't open it.
    public static string GetPlaceUrl(this IUrlHelper url, PlaceDetails? place, bool isArranging = false)
    {
        var arrange = isArranging ? "true" : null;
        return place switch
        {
            null => url.Page("/Index")!,
            { Kind: null } => url.Page("/Spaces/View/View", new { id = place.SpaceId, arrange })!,
            { Kind: NodeKind.Section } => url.Page("/Sections/View/View", new { id = place.Place.NodeId, arrange })!,
            _ => url.Page("/Pages/View/View", new { id = place.Place.NodeId })!,
        };
    }
}
