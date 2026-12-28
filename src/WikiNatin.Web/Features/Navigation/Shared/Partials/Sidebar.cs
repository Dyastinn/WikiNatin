using WikiNatin.Data;

namespace WikiNatin.Web.Features.Navigation;

// The tree of a space (_Tree.cshtml). SpaceLevel is what the user can do in it. CurrentId is the open section or page, or
// null on the page of the space. Headings are those of the open page.
public record Sidebar(
    string SpaceName, AccessLevel SpaceLevel, TreeLevel Tree, long? CurrentId, IReadOnlyList<PageHeading>? Headings = null);

// What _TreeLevel.cshtml needs. CanOpen tells whether the user can open the space or section the level is in.
public record TreeBranch(TreeLevel Level, long? CurrentId, bool CanOpen, IReadOnlyList<PageHeading>? Headings = null);
