namespace WikiNatin.Web.Features.Navigation;

// A heading in the text of a page (_Headings.cshtml). Level is 1 for the biggest headings of the page, whatever size
// they have.
public record PageHeading(string Id, string Text, int Level);
