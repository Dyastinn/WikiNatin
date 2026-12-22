using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Sections;

// What is in a space or section, with buttons to add more (_ChildrenList.cshtml).
public record ChildrenList(long SpaceId, long? SectionId, PagedList<ChildSummary> Children);
