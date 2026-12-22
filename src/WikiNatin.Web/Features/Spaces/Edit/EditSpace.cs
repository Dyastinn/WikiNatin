using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Spaces;

public record EditSpaceCommand(long Id, string Name, string? Description, long UserId);

public class EditSpaceHandler(WikiDbContext db, RequireAccessHandler requireAccess, SpaceSlugSaver slugs)
{
    // False when the space doesn't exist or is deleted.
    public async Task<bool> HandleAsync(EditSpaceCommand command, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForSpace(command.Id), AccessLevel.Edit), cancellationToken);
        var space = await db.Spaces.SingleOrDefaultAsync(space => space.Id == command.Id, cancellationToken);
        if (space is null)
        {
            return false;
        }

        var name = command.Name.Trim();
        var isRenamed = space.Name != name;
        space.Name = name;
        space.Description = command.Description?.Trim();

        if (isRenamed)
        {
            await slugs.SaveAsync(space, cancellationToken);
        }
        else
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return true;
    }
}
