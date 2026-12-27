using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Tags;

namespace WikiNatin.Web.Features.Export;

// Site is our own address, such as https://wiki.example.com.
public record MakeExportQuery(long UserId, AccessPlace Place, ExportFormat Format, string Site);

// Content is null when it would be too big. Whoever gets it has to close it.
public record ExportResult(string Name, Stream? Content);

public class MakeExportHandler(
    ExportReader reader,
    RequireAccessHandler requireAccess,
    ListStoredFilesHandler listFiles,
    ListPageTagsHandler listTags,
    OpenStoredFileHandler openFile,
    IStringLocalizer text,
    ILogger<MakeExportHandler> logger)
{
    // More would keep the server busy for minutes and fill its disk. A section of the space still works then.
    public const int MaxItems = 5_000;
    public const long MaxFileBytes = 1024L * 1024 * 1024;

    private const int PagesAtOnce = 100;

    // A zip with the newest version of the pages the user can view, their images and their attachments. It is made in a
    // temporary file that is gone when the stream is closed.
    public async Task<ExportResult> HandleAsync(MakeExportQuery query, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(query.UserId, query.Place, AccessLevel.View), cancellationToken);
        var entries = await reader.ListAsync(
            query.UserId, place.SpaceId, query.Place.NodeId, query.Format.GetEnding(), cancellationToken);
        if (entries.Count > MaxItems)
        {
            return new ExportResult(place.Name, null);
        }

        var pages = entries.Where(entry => entry.Item.Kind == NodeKind.Page).ToList();
        var files = await listFiles.HandleAsync(
            new ListStoredFilesQuery([.. pages.Select(page => page.Item.Id)], query.UserId), cancellationToken);
        if (files.DistinctBy(file => file.FileId).Sum(file => file.Size) > MaxFileBytes)
        {
            return new ExportResult(place.Name, null);
        }

        var content = await MakeZipAsync(new Contents(place, entries, pages, files), query, cancellationToken);
        logger.LogInformation("User {UserId} exported {Count} pages of space {SpaceId}, from item {ItemId}.",
            query.UserId, pages.Count, place.SpaceId, query.Place.NodeId);
        return new ExportResult(place.Name, content);
    }

    private async Task<Stream> MakeZipAsync(Contents contents, MakeExportQuery query, CancellationToken cancellationToken)
    {
        var content = new FileStream(Path.Combine(Path.GetTempPath(), $"wikinatin-export-{Guid.NewGuid():N}"), new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Options = FileOptions.DeleteOnClose | FileOptions.Asynchronous,
        });
        try
        {
            using (var zip = new ZipArchive(content, ZipArchiveMode.Create, leaveOpen: true))
            {
                await FillAsync(zip, contents, query, cancellationToken);
            }

            content.Position = 0;
        }
        catch
        {
            await content.DisposeAsync();
            throw;
        }

        return content;
    }

    private async Task FillAsync(ZipArchive zip, Contents contents, MakeExportQuery query, CancellationToken cancellationToken)
    {
        var links = new ExportLinks(
            contents.Pages.ToDictionary(page => page.Item.Id, page => page.Path),
            contents.Files.DistinctBy(file => file.FileId).ToDictionary(file => file.FileId, file => $"files/{file.FileId}-{file.Name}"),
            query.Site);
        var writer = new PageWriter(query.Format, links, text["Files.Attachments"]);
        await AddPagesAsync(zip, contents, writer, query.UserId, cancellationToken);
        if (contents.Place.Kind != NodeKind.Page)
        {
            await AddAsync(
                zip, $"index{query.Format.GetEnding()}", writer.WriteIndex(contents.Place.Name, contents.Entries), cancellationToken);
        }

        // Without the images that only older versions of a page have.
        var used = contents.Files.Where(file => !file.IsInText || writer.UsedImages.Contains(file.FileId));
        foreach (var file in used.DistinctBy(file => file.FileId))
        {
            await AddFileAsync(zip, links.Files[file.FileId], file, cancellationToken);
        }
    }

    private async Task AddPagesAsync(
        ZipArchive zip, Contents contents, PageWriter writer, long userId, CancellationToken cancellationToken)
    {
        var attachments = contents.Files
            .Where(file => !file.IsInText)
            .ToLookup(file => file.PageId, file => new ExportedFile(file.FileId, file.Name));
        foreach (var chunk in contents.Pages.Chunk(PagesAtOnce))
        {
            var texts = await reader.ReadTextsAsync(chunk, cancellationToken);
            var tags = await listTags.HandleAsync(
                new ListPageTagsQuery([.. chunk.Select(page => page.Item.Id)], userId), cancellationToken);
            foreach (var page in chunk)
            {
                var id = page.Item.Id;
                var tagLine = tags.Contains(id)
                    ? text["Export.Tags", string.Join(", ", tags[id].Select(tag => tag.Name))].Value
                    : null;
                var exported = new ExportedPage(
                    page.Item.Title, texts.GetValueOrDefault(id, ""), page.Path, tagLine, [.. attachments[id]]);
                await AddAsync(zip, page.Path, writer.WritePage(exported), cancellationToken);
            }
        }
    }

    private async Task AddFileAsync(ZipArchive zip, string path, StoredFileOfPage file, CancellationToken cancellationToken)
    {
        await using var stored = openFile.Handle(new OpenStoredFileQuery(file.StorageKey));
        if (stored is null)
        {
            logger.LogError("File {FileId} is in the database, but not on disk.", file.FileId);
            return;
        }

        await using var entry = zip.CreateEntry(path, CompressionLevel.Fastest).Open();
        await stored.CopyToAsync(entry, cancellationToken);
    }

    private static async Task AddAsync(ZipArchive zip, string path, string content, CancellationToken cancellationToken)
    {
        await using var entry = zip.CreateEntry(path).Open();
        await entry.WriteAsync(Encoding.UTF8.GetBytes(content), cancellationToken);
    }

    // Entries are the pages and sections. Pages are only the pages of those.
    private record Contents(
        PlaceDetails Place, IReadOnlyList<ExportEntry> Entries, IReadOnlyList<ExportEntry> Pages, IReadOnlyList<StoredFileOfPage> Files);
}
