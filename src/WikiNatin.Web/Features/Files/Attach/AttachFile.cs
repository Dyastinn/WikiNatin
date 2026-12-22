using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Files;

// Adds a file to a page.
public record AttachFileCommand(long PageId, long UserId, string Name, Stream Content);

public enum AttachFileResult
{
    Attached,
    Empty,
    TooBig,
    TypeNotAllowed,

    // The content isn't what the end of the name says, or it is damaged.
    WrongContent,
    TooManyPixels,
    AnimatedNotAllowed,
    TooManyFiles,
}

public class AttachFileHandler(
    WikiDbContext db,
    RequireAccessHandler requireAccess,
    FileStore store,
    GetUploadLimitsHandler getLimits,
    ILogger<AttachFileHandler> logger)
{
    public async Task<AttachFileResult> HandleAsync(AttachFileCommand command, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.PageId), AccessLevel.Edit), cancellationToken);
        if (place.Kind != NodeKind.Page)
        {
            throw new NoAccessException(canView: false);
        }

        var limits = await getLimits.HandleAsync(cancellationToken);
        var size = command.Content.Length;
        var name = FileName.Clean(command.Name);
        var extension = FileName.GetExtension(name);
        if (size == 0)
        {
            return AttachFileResult.Empty;
        }

        if (size > limits.MaxBytes)
        {
            return AttachFileResult.TooBig;
        }

        if (!limits.Types.Contains(extension))
        {
            return AttachFileResult.TypeNotAllowed;
        }

        if (await db.PageFiles.CountAsync(file => file.NodeId == command.PageId, cancellationToken) >= limits.MaxFiles)
        {
            return AttachFileResult.TooManyFiles;
        }

        var content = command.Content;
        if (FileType.IsImage(extension))
        {
            var bytes = new byte[size];
            await content.ReadExactlyAsync(bytes, cancellationToken);
            var (problem, cleaned) = await ImageCleaner.CleanAsync(extension, bytes, cancellationToken);
            if (problem != ImageProblem.None)
            {
                return problem switch
                {
                    ImageProblem.TooManyPixels => AttachFileResult.TooManyPixels,
                    ImageProblem.Animated => AttachFileResult.AnimatedNotAllowed,
                    _ => AttachFileResult.WrongContent,
                };
            }

            content = new MemoryStream(cleaned);
        }
        else
        {
            var start = new byte[4096];
            var length = await content.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, cancellationToken);
            if (!FileType.Matches(extension, start.AsSpan(0, length)))
            {
                return AttachFileResult.WrongContent;
            }

            content.Position = 0;
        }

        size = content.Length;
        var key = await store.SaveAsync(content, cancellationToken);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var file = new StoredFile
            {
                Name = name,
                StorageKey = key,
                ContentType = FileType.GetContentType(extension),
                Size = size,
                CreatedAt = now,
                CreatedById = command.UserId,
            };
            db.PageFiles.Add(new PageFile { NodeId = command.PageId, File = file, AddedAt = now, AddedById = command.UserId });
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("User {UserId} added file {FileId} of {Size} bytes to page {PageId}.",
                command.UserId, file.Id, size, command.PageId);
        }
        catch
        {
            store.Delete(key);
            throw;
        }

        return AttachFileResult.Attached;
    }
}
