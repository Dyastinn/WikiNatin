using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Export;

// Site is our own address, such as https://wiki.example.com.
public record MakeExportQuery(long UserId, AccessPlace Place, ExportFormat Format, string Site);

// Content is null when it would be too big. Whoever gets it has to close it.
public record ExportResult(string Name, Stream? Content);

public class MakeExportHandler(
    WikiDbContext db,
    RequireAccessHandler requireAccess,
    ListStoredFilesHandler listFiles,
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
        var visible = db.AccessInSpaces(query.UserId, place.SpaceId).Select(access => access.NodeId);
        var items = await db.Nodes
            .Where(node => node.SpaceId == place.SpaceId && visible.Contains(node.Id))
            .OrderBy(node => node.Position)
            .ThenBy(node => node.Id)
            .Select(node => new ExportItem(node.Id, node.ParentId, node.Kind, node.Title))
            .ToListAsync(cancellationToken);
        var ending = query.Format == ExportFormat.Markdown ? ".md" : ".html";
        var entries = ExportTree.Create(items, query.Place.NodeId, ending);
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
                await FillAsync(zip, place, entries, pages, files, query, cancellationToken);
            }

            content.Position = 0;
        }
        catch
        {
            await content.DisposeAsync();
            throw;
        }

        logger.LogInformation("User {UserId} exported {Count} pages of space {SpaceId}, from item {ItemId}.",
            query.UserId, pages.Count, place.SpaceId, query.Place.NodeId);
        return new ExportResult(place.Name, content);
    }

    private async Task FillAsync(
        ZipArchive zip,
        PlaceDetails place,
        IReadOnlyList<ExportEntry> entries,
        List<ExportEntry> pages,
        IReadOnlyList<StoredFileOfPage> files,
        MakeExportQuery query,
        CancellationToken cancellationToken)
    {
        var names = files.DistinctBy(file => file.FileId).ToDictionary(file => file.FileId, file => file.Name);
        var links = new ExportLinks(
            pages.ToDictionary(page => page.Item.Id, page => page.Path),
            names.ToDictionary(file => file.Key, file => $"files/{file.Key}-{file.Value}"),
            query.Site);
        var attachments = files.Where(file => !file.IsInText).ToLookup(file => file.PageId, file => file.FileId);
        var used = attachments.SelectMany(page => page).ToHashSet();
        foreach (var chunk in pages.Chunk(PagesAtOnce))
        {
            var ids = chunk.Select(page => page.Item.Id).ToArray();
            var texts = await db.PageRevisions
                .Where(revision => ids.Contains(revision.NodeId)
                    && !db.PageRevisions.Any(newer => newer.NodeId == revision.NodeId && newer.Number > revision.Number))
                .Select(revision => new { revision.NodeId, revision.Html })
                .ToDictionaryAsync(revision => revision.NodeId, revision => revision.Html, cancellationToken);
            foreach (var page in chunk)
            {
                await AddAsync(zip, page.Path, PageWriter.WritePage(
                    page.Item.Title,
                    texts.GetValueOrDefault(page.Item.Id, ""),
                    page.Path,
                    [.. attachments[page.Item.Id]],
                    text["Files.Attachments"].Value,
                    names,
                    links,
                    query.Format,
                    used), cancellationToken);
            }
        }

        if (place.Kind != NodeKind.Page)
        {
            var ending = query.Format == ExportFormat.Markdown ? ".md" : ".html";
            await AddAsync(zip, $"index{ending}", PageWriter.WriteIndex(place.Name, entries, query.Format), cancellationToken);
        }

        foreach (var file in files.DistinctBy(file => file.FileId).Where(file => used.Contains(file.FileId)))
        {
            await using var stored = openFile.Handle(new OpenStoredFileQuery(file.StorageKey));
            if (stored is null)
            {
                logger.LogError("File {FileId} is in the database, but not on disk.", file.FileId);
                continue;
            }

            await using var entry = zip.CreateEntry(links.Files[file.FileId], CompressionLevel.Fastest).Open();
            await stored.CopyToAsync(entry, cancellationToken);
        }
    }

    private static async Task AddAsync(ZipArchive zip, string path, string content, CancellationToken cancellationToken)
    {
        await using var entry = zip.CreateEntry(path).Open();
        await entry.WriteAsync(Encoding.UTF8.GetBytes(content), cancellationToken);
    }
}
