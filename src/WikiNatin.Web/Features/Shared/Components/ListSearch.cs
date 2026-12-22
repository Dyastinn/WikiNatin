namespace WikiNatin.Web.Features.Shared;

// What _ListSearch.cshtml needs: the search box above a table. Words is what is searched for now. Size stays the same.
public record ListSearch(string Label, string? Words, int Size);
