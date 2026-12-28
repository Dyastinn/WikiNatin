namespace WikiNatin.Web.Features.Pages;

// Says that the form shows a draft (_DraftNotice.cshtml).
public record DraftNotice(DateTimeOffset SavedAt, string DeleteUrl);
