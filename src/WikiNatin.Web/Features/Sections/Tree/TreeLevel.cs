using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

// What is directly in a space or section, as shown in the sidebar (_TreeLevel.cshtml).
public record TreeLevel(long SpaceId, long? SectionId, IReadOnlyList<TreeItem> Items, bool HasMore);

// Inside is null for a page, and for a section that is closed.
public record TreeItem(long Id, NodeKind Kind, string Title, TreeLevel? Inside = null);
