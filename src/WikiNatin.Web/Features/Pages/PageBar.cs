namespace WikiNatin.Web.Features.Pages;

// The bar that stays on top while writing a page (_PageBar.cshtml).
// Without PlaceUrl, the person can't open the place, so only its name is shown.
public record PageBar(string Heading, string PlaceName, string? PlaceUrl, string CancelUrl);
