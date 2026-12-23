using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Tags;

namespace WikiNatin.Web.Features.Export;

public record GetPdfContentQuery(long UserId, AccessPlace Place);

public record PdfAttachment(long Id, string Name);

// Html is null for a section.
public record PdfItem(
    long Id, string Title, int Depth, string? Html, IReadOnlyList<string> Tags, IReadOnlyList<PdfAttachment> Attachments);

public record PdfContent(string Name, bool IsPage, IReadOnlyList<PdfItem> Items);

public class GetPdfContentHandler(
    RequireAccessHandler requireAccess, ExportReader reader, ListStoredFilesHandler listFiles, ListPageTagsHandler listTags)
{
    // The browser keeps all of it in memory.
    public const int MaxItems = 500;
    public const long MaxImageBytes = 100L * 1024 * 1024;

    // What js/export-pdf.js needs to make the PDF in the browser of the user. Null when that would be too much. The browser
    // gets the images from /files, which checks access itself.
    public async Task<PdfContent?> HandleAsync(GetPdfContentQuery query, CancellationToken cancellationToken)
    {
        var place = await requireAccess.HandleAsync(
            new RequireAccessQuery(query.UserId, query.Place, AccessLevel.View), cancellationToken);
        var entries = await reader.ListAsync(query.UserId, place.SpaceId, query.Place.NodeId, ".pdf", cancellationToken);
        if (entries.Count > MaxItems)
        {
            return null;
        }

        var pages = entries.Where(entry => entry.Item.Kind == NodeKind.Page).ToList();
        var files = await listFiles.HandleAsync(
            new ListStoredFilesQuery([.. pages.Select(page => page.Item.Id)], query.UserId), cancellationToken);
        if (files.Where(file => file.IsInText).DistinctBy(file => file.FileId).Sum(file => file.Size) > MaxImageBytes)
        {
            return null;
        }

        var texts = await reader.ReadTextsAsync(pages, cancellationToken);
        var tags = await listTags.HandleAsync(
            new ListPageTagsQuery([.. pages.Select(page => page.Item.Id)], query.UserId), cancellationToken);
        var attachments = files.Where(file => !file.IsInText).ToLookup(file => file.PageId, file => new PdfAttachment(file.FileId, file.Name));
        return new PdfContent(
            place.Name,
            place.Kind == NodeKind.Page,
            [.. entries.Select(entry => new PdfItem(
                entry.Item.Id,
                entry.Item.Title,
                entry.Depth,
                entry.Item.Kind == NodeKind.Page ? texts.GetValueOrDefault(entry.Item.Id, "") : null,
                [.. tags[entry.Item.Id].Select(tag => tag.Name)],
                [.. attachments[entry.Item.Id]]))]);
    }
}
