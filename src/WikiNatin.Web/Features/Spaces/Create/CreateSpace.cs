using WikiNatin.Data;

namespace WikiNatin.Web.Features.Spaces;

public record CreateSpaceCommand(string Name, string? Description);

public class CreateSpaceHandler(WikiDbContext db, SpaceSlugSaver slugs)
{
    // Returns the new space's id.
    public async Task<long> HandleAsync(CreateSpaceCommand command, CancellationToken cancellationToken)
    {
        var space = new Space
        {
            Name = command.Name.Trim(),
            Slug = "",
            Description = command.Description?.Trim(),
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Spaces.Add(space);
        await slugs.SaveAsync(space, cancellationToken);

        return space.Id;
    }
}
