using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;

namespace WikiNatin.Web.Features.Search;

// Version is the one of the list that the Admin started from.
public record SaveVariantsCommand(string? Text, string? Version, long UserId);

public enum SaveVariantsStatus
{
    Saved,
    TooManyGroups,

    // A line with only one word.
    OneWord,
    TooManyWords,

    // Not only letters and numbers, or too long.
    WordNotValid,

    // Someone else changed the list in the meantime.
    Conflict,
}

// Problem is the line or word that is wrong. Then nothing is saved.
public record SaveVariantsResult(SaveVariantsStatus Status, string? Problem = null);

public partial class SaveVariantsHandler(
    WikiDbContext db,
    GetVariantsHandler getVariants,
    RecordAuditHandler recordAudit,
    IStringLocalizer text,
    ILogger<SaveVariantsHandler> logger)
{
    public const int MaxGroups = 500;
    public const int MaxWords = 20;

    private static readonly char[] LineEnds = ['\r', '\n'];
    private static readonly char[] Separators = [' ', '\t', ',', ';', '='];

    // Replaces the whole list. Searches use it right away.
    public async Task<SaveVariantsResult> HandleAsync(SaveVariantsCommand command, CancellationToken cancellationToken)
    {
        var (groups, problem) = Read(command.Text ?? "");
        if (problem is not null)
        {
            return problem;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Two Admins who save at once wait for each other here, so the second one sees what the first one saved.
        await db.Database.ExecuteSqlAsync($"LOCK TABLE spelling_variants IN SHARE ROW EXCLUSIVE MODE", cancellationToken);
        if ((await getVariants.HandleAsync(cancellationToken)).Version != command.Version)
        {
            return new SaveVariantsResult(SaveVariantsStatus.Conflict);
        }

        await db.SpellingVariants.ExecuteDeleteAsync(cancellationToken);
        db.SpellingVariants.AddRange(groups);
        await db.SaveChangesAsync(cancellationToken);
        await recordAudit.HandleAsync(
            new RecordAuditCommand(command.UserId, AuditAction.WordListChanged, "", text["Audit.LineCount", groups.Count]), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} saved {Count} groups of spelling variants.", command.UserId, groups.Count);
        return new SaveVariantsResult(SaveVariantsStatus.Saved);
    }

    // Every line is a group of words. With a problem, the groups can't be used.
    private static (List<SpellingVariant> Groups, SaveVariantsResult? Problem) Read(string text)
    {
        var groups = new List<SpellingVariant>();
        foreach (var line in text.Split(LineEnds, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] words = [.. line
                .Normalize(NormalizationForm.FormC)
                .ToLowerInvariant()
                .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct()];
            if (words.Length == 0)
            {
                continue;
            }

            if (FindProblem(line, words) is { } problem)
            {
                return ([], problem);
            }

            groups.Add(new SpellingVariant { Words = words });
        }

        return groups.Count > MaxGroups ? ([], new SaveVariantsResult(SaveVariantsStatus.TooManyGroups)) : (groups, null);
    }

    private static SaveVariantsResult? FindProblem(string line, string[] words)
    {
        if (words.FirstOrDefault(word => !Word().IsMatch(word)) is { } wrong)
        {
            return new SaveVariantsResult(SaveVariantsStatus.WordNotValid, wrong);
        }

        return words.Length switch
        {
            1 => new SaveVariantsResult(SaveVariantsStatus.OneWord, line.Trim()),
            > MaxWords => new SaveVariantsResult(SaveVariantsStatus.TooManyWords, line.Trim()),
            _ => null,
        };
    }

    // Letters and numbers, or letters with hyphens between them. Postgres keeps those as one word.
    [GeneratedRegex(@"\A(?=.{1,50}\z)([\p{L}\p{Nd}]+|\p{L}+(-\p{L}+)+)\z")]
    private static partial Regex Word();
}
