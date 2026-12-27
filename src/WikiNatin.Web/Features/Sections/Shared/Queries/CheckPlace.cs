using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Sections;

// Without a section, the place is the top level of the space.
public record CheckPlaceQuery(long SpaceId, long? SectionId);

public class CheckPlaceHandler(WikiDbContext db)
{
    // True when something can be created there: the space exists, and the section is really a section in it.
    // Not whether the user may: whoever calls it checks that with RequireAccessHandler.
    public Task<bool> HandleAsync(CheckPlaceQuery query, CancellationToken cancellationToken) =>
        query.SectionId is null
            ? db.Spaces.AnyAsync(space => space.Id == query.SpaceId, cancellationToken)
            : db.Nodes.AnyAsync(
                node => node.Id == query.SectionId
                    && node.SpaceId == query.SpaceId
                    && node.Kind == NodeKind.Section,
                cancellationToken);
}
