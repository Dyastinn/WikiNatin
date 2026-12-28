using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// What is in a space or section (_ChildrenList.cshtml), and the actions for it (_ListActions.cshtml).
// The actions need CanEdit. While arranging, each row also has a grip to drag it and a menu.
public record ChildrenList(long SpaceId, long? SectionId, PagedList<ChildSummary> Children, bool IsArranging, bool CanEdit);
