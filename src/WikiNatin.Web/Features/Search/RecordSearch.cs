using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Search;

// Has no user on purpose.
public record RecordSearchCommand(string Words, int FoundCount);

public partial class RecordSearchHandler(WikiDbContext db)
{
    private const int MaxLength = 200;

    // Remembers a search for a year. Returns its id, for the links of the results.
    public async Task<Guid> HandleAsync(RecordSearchCommand command, CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await db.SearchRecords.Where(record => record.SearchedOn < today.AddYears(-1)).ExecuteDeleteAsync(cancellationToken);
        db.SearchRecords.Add(new SearchRecord
        {
            Id = id,
            Words = Clean(command.Words),
            FoundCount = command.FoundCount,
            SearchedOn = today,
        });
        await db.SaveChangesAsync(cancellationToken);
        return id;
    }

    // One way to write it, so the same searches are counted together. Postgres refuses a null character and half of an
    // emoji, which cutting could leave.
    private static string Clean(string words)
    {
        var clean = Spaces().Replace(words, " ").Trim().ToLowerInvariant();
        return clean.Length <= MaxLength
            ? clean
            : clean[..(char.IsHighSurrogate(clean[MaxLength - 1]) ? MaxLength - 1 : MaxLength)];
    }

    [GeneratedRegex(@"[\0\s]+")]
    private static partial Regex Spaces();
}
