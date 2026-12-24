namespace WikiNatin.Web.Features.Search;

// A page about one space puts this in ViewData[SearchPlace.Key], so the search box in the top bar searches only there.
public record SearchPlace(long SpaceId, string SpaceName)
{
    public const string Key = "SearchPlace";
}
