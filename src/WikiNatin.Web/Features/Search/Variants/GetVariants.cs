using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Search;

public record GetVariantsQuery;

public class GetVariantsHandler(WikiDbContext db)
{
    // As an Admin writes them: a group on each line.
    public async Task<string> HandleAsync(GetVariantsQuery query, CancellationToken cancellationToken)
    {
        var groups = await db.SpellingVariants
            .OrderBy(variant => variant.Id)
            .Select(variant => variant.Words)
            .ToListAsync(cancellationToken);
        return string.Join('\n', groups.Select(words => string.Join(' ', words)));
    }
}
