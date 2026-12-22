namespace WikiNatin.Web.Features.Sections;

// The tree of a space. CurrentId is the open section or page, or null on the page of the space (_Tree.cshtml).
public record Sidebar(string SpaceName, TreeLevel Tree, long? CurrentId);

// What _TreeLevel.cshtml needs.
public record TreeBranch(TreeLevel Level, long? CurrentId);
