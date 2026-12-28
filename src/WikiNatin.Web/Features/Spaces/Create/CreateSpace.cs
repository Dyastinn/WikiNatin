using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Spaces;

// UserId is who makes it.
public record CreateSpaceCommand(string Name, string? Description, long UserId, NewPicture? Picture = null);

public class CreateSpaceHandler(
    WikiDbContext db, SpaceSlugSaver slugs, StorePictureHandler storePicture, GiveCreatorAccessHandler giveCreatorAccess)
{
    public async Task<SaveSpaceResult> HandleAsync(CreateSpaceCommand command, CancellationToken cancellationToken)
    {
        if (!await db.CanCreateSpacesAsync(command.UserId, cancellationToken))
        {
            return new SaveSpaceResult(null);
        }

        // Before the transaction, because a file on disk can't be rolled back.
        var picture = command.Picture is null
            ? null
            : await storePicture.HandleAsync(
                new StorePictureCommand(command.Picture, command.UserId, SpaceForm.PictureSide), cancellationToken);
        if (picture is not null and not { Status: StoreFileStatus.Stored })
        {
            return new SaveSpaceResult(null, picture.Status);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var space = new Space
        {
            Name = command.Name.Trim(),
            Slug = "",
            Description = command.Description?.Trim(),
            PictureId = picture?.FileId,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedById = command.UserId,
        };
        db.Spaces.Add(space);
        await slugs.SaveAsync(space, cancellationToken);
        var managedBy = await giveCreatorAccess.HandleAsync(
            new GiveCreatorAccessCommand(command.UserId, space.Id, space.Name), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new SaveSpaceResult(space.Id, ManagedBy: managedBy);
    }
}
