namespace WikiNatin.Web.Features.Sections;

// What can be done with a section or page as a whole (_ItemActions.cshtml).
public record ItemActions(long Id, bool CanCopy, bool CanMove);
