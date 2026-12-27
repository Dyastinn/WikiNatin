namespace WikiNatin.Web.Features.Navigation;

// Space › Section › Section, shown above a title (_PathTrail.cshtml).
// What the user can't view is only a name, without a link (D13).
public record PathTrail(long SpaceId, string SpaceName, bool CanViewSpace, IReadOnlyList<PathSection> Sections);
