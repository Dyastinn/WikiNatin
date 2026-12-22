using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// What is in a space or section, with buttons to add more (_ChildrenList.cshtml).
// The buttons need CanEdit. While arranging, each row also has a grip to drag it and a menu.
public record ChildrenList(long SpaceId, long? SectionId, PagedList<ChildSummary> Children, bool IsArranging, bool CanEdit);
