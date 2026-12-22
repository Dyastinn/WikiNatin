using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Spaces;

// Without a new picture, the space keeps the one it has, unless it is removed.
public record EditSpaceCommand(
    long Id, string Name, string? Description, long UserId, NewPicture? Picture = null, bool RemovePicture = false);

public class EditSpaceHandler(
    WikiDbContext db, RequireAccessHandler requireAccess, SpaceSlugSaver slugs, StorePictureHandler storePicture)
{
    public async Task<SaveSpaceResult> HandleAsync(EditSpaceCommand command, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForSpace(command.Id), AccessLevel.Edit), cancellationToken);
        var picture = command.Picture is null
            ? null
            : await storePicture.HandleAsync(
                new StorePictureCommand(command.Picture, command.UserId, SpaceForm.PictureSide), cancellationToken);
        if (picture is not null and not { Status: StoreFileStatus.Stored })
        {
            return new SaveSpaceResult(null, picture.Status);
        }

        var space = await db.Spaces.SingleOrDefaultAsync(space => space.Id == command.Id, cancellationToken);
        if (space is null)
        {
            return new SaveSpaceResult(null);
        }

        var name = command.Name.Trim();
        var isRenamed = space.Name != name;
        space.Name = name;
        space.Description = command.Description?.Trim();

        if (picture is not null || command.RemovePicture)
        {
            space.PictureId = picture?.FileId;
        }

        if (isRenamed)
        {
            await slugs.SaveAsync(space, cancellationToken);
        }
        else
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return new SaveSpaceResult(space.Id);
    }
}
