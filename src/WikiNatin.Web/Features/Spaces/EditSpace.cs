using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Spaces;

public record EditSpaceCommand(long Id, string Name, string? Description);

public class EditSpaceHandler(WikiDbContext db, SpaceSlugSaver slugs)
{
    // False when the space doesn't exist or is deleted.
    public async Task<bool> HandleAsync(EditSpaceCommand command, CancellationToken cancellationToken)
    {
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
