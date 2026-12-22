namespace WikiNatin.Web.Features.Shared;

// What _Pager.cshtml needs: links to the pages before and after this one.
// Extra is added to those links, for example "&arrange=true". Name is only needed for a second list on a page.
public record Pager(int Page, bool HasMore, string? Extra = null, string Name = "p");
