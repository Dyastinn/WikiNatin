using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Spaces;

// UserId is who makes it.
public record CreateSpaceCommand(string Name, string? Description, long UserId);

public class CreateSpaceHandler(WikiDbContext db, SpaceSlugSaver slugs)
{
    // Returns the new space's id, or null when the user can't create spaces.
    public async Task<long?> HandleAsync(CreateSpaceCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await db.CanCreateSpacesAsync(command.UserId, cancellationToken))
        {
            return null;
        }

        var space = new Space
        {
            Name = command.Name.Trim(),
            Slug = "",
            Description = command.Description?.Trim(),
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedById = command.UserId,
        };
        db.Spaces.Add(space);
        await slugs.SaveAsync(space, cancellationToken);
        await GiveManageAsync(space.Id, command.UserId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return space.Id;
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
