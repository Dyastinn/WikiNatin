namespace WikiNatin.Web.Features.Tags;

// What _TagChoices.cshtml needs: the tags that saving gives to the page.
public record TagChoices(IReadOnlyList<string?> Names);
