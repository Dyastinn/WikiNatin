using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

// Every upload goes through here: checks a file, puts it on disk and in the database. Only who uploaded it can
// open it, until a page is saved with it. With a MaxSide, only an image is accepted, and made that small, because it is
// loaded with many others. Whoever calls this checks the access.
public record StoreFileCommand(
    long UserId, string Name, Stream Content, UploadLimits Limits, int? MaxSide = null);

public enum StoreFileStatus
{
    Stored,
    Empty,
    TooBig,
    TypeNotAllowed,

    // The content isn't what the end of the name says, or it is damaged.
    WrongContent,
    TooManyPixels,
    AnimatedNotAllowed,
    NotAnImage,
    TooManyNotSaved,
    Infected,

    // The virus scanner didn't answer.
    NotScanned,
}

public record StoreFileResult(StoreFileStatus Status, long FileId = 0);

public class StoreFileHandler(
    WikiDbContext db, FileStore store, VirusScanner scanner, ILogger<StoreFileHandler> logger)
{
    // Files of one person that nothing uses yet. Without this, someone could fill the disk without anyone seeing it.
    // More than FileSettings.MaxMegabytes can be, so there is always room for one.
    public const long MaxNotSavedBytes = 1024 * FileSize.Megabyte;

    public async Task<StoreFileResult> HandleAsync(StoreFileCommand command, CancellationToken cancellationToken)
    {
        var size = command.Content.Length;
        var name = FileName.Clean(command.Name);
        var extension = FileName.GetExtension(name);
        if (size == 0)
        {
            return new StoreFileResult(StoreFileStatus.Empty);
        }

        if (size > command.Limits.MaxBytes)
        {
            return new StoreFileResult(StoreFileStatus.TooBig);
        }

        if (!command.Limits.Types.Contains(extension))
        {
            return new StoreFileResult(StoreFileStatus.TypeNotAllowed);
        }

        if (command.MaxSide is not null && !FileType.IsImage(extension))
        {
            return new StoreFileResult(StoreFileStatus.NotAnImage);
        }

        if (await GetNotSavedSizeAsync(command.UserId, cancellationToken) + size > MaxNotSavedBytes)
        {
            return new StoreFileResult(StoreFileStatus.TooManyNotSaved);
        }

        // Before anything else opens it.
        var scan = await scanner.ScanAsync(command.Content, cancellationToken);
        if (scan != ScanResult.Clean)
        {
            return new StoreFileResult(scan == ScanResult.Infected ? StoreFileStatus.Infected : StoreFileStatus.NotScanned);
        }

        var (problem, content) = await CheckContentAsync(extension, command.Content, command.MaxSide, cancellationToken);
        if (problem is not null)
        {
            return new StoreFileResult(problem.Value);
        }

        size = content.Length;
        if (command.MaxSide is not null)
        {
            (name, extension) = ("picture.webp", "webp");
        }

        var key = await store.SaveAsync(content, cancellationToken);
        try
        {
            var file = new StoredFile
            {
                Name = name,
                StorageKey = key,
                ContentType = FileType.GetContentType(extension),
                Size = size,
                CreatedAt = DateTimeOffset.UtcNow,
                CreatedById = command.UserId,
            };
            db.Files.Add(file);
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("User {UserId} added file {FileId} of {Size} bytes.", command.UserId, file.Id, size);
            return new StoreFileResult(StoreFileStatus.Stored, file.Id);
        }
        catch
        {
            store.Delete(key);
            throw;
        }
    }

    private async Task<long> GetNotSavedSizeAsync(long userId, CancellationToken cancellationToken) =>
        await db.NotSavedYet(userId).SumAsync(file => file.Size, cancellationToken);

    // The content to keep: an image is saved again, anything else stays as it is.
    private static async Task<(StoreFileStatus? Problem, Stream Content)> CheckContentAsync(
        string extension, Stream content, int? maxSide, CancellationToken cancellationToken)
    {
        if (FileType.IsImage(extension))
        {
            var bytes = new byte[content.Length];
            await content.ReadExactlyAsync(bytes, cancellationToken);
            var (problem, cleaned) = maxSide is null
                ? await ImageCleaner.CleanAsync(extension, bytes, cancellationToken)
                : await ImageCleaner.ShrinkAsync(extension, bytes, maxSide.Value, cancellationToken);
            return problem switch
            {
                ImageProblem.None => (null, new MemoryStream(cleaned)),
                ImageProblem.TooManyPixels => (StoreFileStatus.TooManyPixels, content),
                ImageProblem.Animated => (StoreFileStatus.AnimatedNotAllowed, content),
                _ => (StoreFileStatus.WrongContent, content),
            };
        }

        var start = new byte[4096];
        var length = await content.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, cancellationToken);
        content.Position = 0;
        return (FileType.Matches(extension, start.AsSpan(0, length)) ? null : StoreFileStatus.WrongContent, content);
    }
}
