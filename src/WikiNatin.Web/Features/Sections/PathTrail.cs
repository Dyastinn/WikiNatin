namespace WikiNatin.Web.Features.Sections;

// Space › Section › Section, shown above a title (_PathTrail.cshtml).
public record PathTrail(long SpaceId, string SpaceName, IReadOnlyList<PathSection> Sections);
