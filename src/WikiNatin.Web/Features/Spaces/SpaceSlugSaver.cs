using Microsoft.EntityFrameworkCore;
using Npgsql;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Spaces;

// Saves a new or renamed space with a slug no other space has.
public class SpaceSlugSaver(WikiDbContext db)
{
    private const int MaxAttempts = 10;

    public async Task SaveAsync(Space space, CancellationToken cancellationToken)
    {
        var slug = Slug.From(space.Name, fallback: "space");

        for (var attempt = 1; ; attempt++)
        {
            // Deleted spaces keep their slug, so they count as taken too.
            var taken = await db.Spaces
                .IgnoreQueryFilters()
                .Where(other => other.Id != space.Id && other.Slug.StartsWith(slug))
                .Select(other => other.Slug)
                .ToHashSetAsync(cancellationToken);
            space.Slug = Slug.MakeUnique(slug, taken);

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateException error) when (attempt < MaxAttempts
                && error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Someone took the slug between the check and the save. Look again.
            }
        }
    }
}
