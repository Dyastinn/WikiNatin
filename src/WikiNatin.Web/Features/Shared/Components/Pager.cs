namespace WikiNatin.Web.Features.Shared;

// What _Pager.cshtml needs: links to the pages before and after this one.
public record Pager(int Page, bool HasMore);
