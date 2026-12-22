namespace WikiNatin.Web.Features.Pages;

// The bar that stays on top while writing a page (_PageBar.cshtml).
public record PageBar(string Heading, long SpaceId, string SpaceName, string CancelUrl);
