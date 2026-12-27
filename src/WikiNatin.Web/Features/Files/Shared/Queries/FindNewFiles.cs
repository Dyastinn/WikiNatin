using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

public record FindNewFilesQuery(long UserId, IReadOnlyCollection<long> FileIds);

public record NewFile(long Id, string Name);

public class FindNewFilesHandler(WikiDbContext db)
{
    // The ones the user uploaded and nobody saved yet. Only those can become attachments. Otherwise, sending the number
    // of a hidden file would open it.
    public async Task<IReadOnlyList<NewFile>> HandleAsync(FindNewFilesQuery query, CancellationToken cancellationToken) =>
        query.FileIds.Count == 0
            ? []
            : await db.NotSavedYet(query.UserId)
                .Where(file => query.FileIds.Contains(file.Id))
                .OrderBy(file => file.Id)
                .Select(file => new NewFile(file.Id, file.Name))
                .ToListAsync(cancellationToken);
}
