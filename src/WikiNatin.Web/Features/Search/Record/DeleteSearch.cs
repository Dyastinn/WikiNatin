using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Search;

public record DeleteSearchCommand(string Words, long UserId);

public class DeleteSearchHandler(WikiDbContext db, ILogger<DeleteSearchHandler> logger)
{
    // Really deletes every search for these words, for example when someone typed a password. The log doesn't say them.
    public async Task HandleAsync(DeleteSearchCommand command, CancellationToken cancellationToken)
    {
        var count = await db.SearchRecords.Where(record => record.Words == command.Words).ExecuteDeleteAsync(cancellationToken);
        logger.LogInformation("User {UserId} deleted {Count} recorded searches.", command.UserId, count);
    }
}
