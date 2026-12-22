namespace WikiNatin.Web.Features.Shared;

// What _SearchBox.cshtml needs. With a place, it searches only there until someone removes the place from the box.
// Words are what the page shows results for.
public record SearchBox(SearchPlace? Place, string? Words = null);
