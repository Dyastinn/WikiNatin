using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;

namespace WikiNatin.Web.Features.Spaces;

// UserId is who makes it.
public record CreateSpaceCommand(string Name, string? Description, long UserId, NewPicture? Picture = null);

public class CreateSpaceHandler(WikiDbContext db, SpaceSlugSaver slugs, StorePictureHandler storePicture)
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
        await GiveManageAsync(space.Id, command.UserId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new SaveSpaceResult(space.Id);
    }

    // Otherwise the user couldn't open their own space. The role that let them create it gets manage, unless they can
    // manage it already, such as Admin. With several such roles, the one with the fewest people.
    private Task GiveManageAsync(long spaceId, long userId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO grants (role_id, space_id, level)
            SELECT r.id, {spaceId}, {(int)AccessLevel.Manage}
            FROM roles r
            JOIN user_roles mine ON mine.role_id = r.id AND mine.user_id = {userId}
            WHERE r.can_create_spaces AND access_to_space({userId}, {spaceId}) < {(int)AccessLevel.Manage}
            ORDER BY (SELECT count(*) FROM user_roles member WHERE member.role_id = r.id), r.id
            LIMIT 1
            """,
            cancellationToken);
}
