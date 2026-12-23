using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Export;

// ?space=1 or ?item=5 (a section or page) is what to export. Without a format, it asks for one.
public class DownloadModel(
    RequireAccessHandler requireAccess,
    MakeExportHandler makeExport,
    GetPdfContentHandler getPdfContent,
    RecordAuditHandler recordAudit) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "space")]
    public long? SpaceId { get; set; }

    [BindProperty(SupportsGet = true, Name = "item")]
    public long? ItemId { get; set; }

    public PlaceDetails Place { get; private set; } = null!;

    public bool IsTooBig { get; private set; }

    public async Task<IActionResult> OnGetAsync(string? format, CancellationToken cancellationToken)
    {
        if (GetPlace() is not { } place)
        {
            return NotFound();
        }

        var userId = User.GetUserId()!.Value;
        Place = await requireAccess.HandleAsync(new RequireAccessQuery(userId, place, AccessLevel.View), cancellationToken);
        if (format is not ("html" or "markdown"))
        {
            return Page();
        }

        var export = await makeExport.HandleAsync(
            new MakeExportQuery(
                userId, place, format == "html" ? ExportFormat.Html : ExportFormat.Markdown, $"{Request.Scheme}://{Request.Host}"),
            cancellationToken);
        if (export.Content is null)
        {
            IsTooBig = true;
            return Page();
        }

        await recordAudit.HandleAsync(
            new RecordAuditCommand(userId, AuditAction.PagesExported, Place.FullName, format == "html" ? "HTML" : "Markdown"), cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        return File(export.Content, "application/zip", $"{Slug.From(export.Name, "export")}-{format}.zip");
    }

    // The browser makes the PDF itself (js/export-pdf.js), so the server needs no program for it.
    public async Task<IActionResult> OnGetPdfAsync(CancellationToken cancellationToken)
    {
        if (GetPlace() is not { } place)
        {
            return NotFound();
        }

        var userId = User.GetUserId()!.Value;
        Place = await requireAccess.HandleAsync(new RequireAccessQuery(userId, place, AccessLevel.View), cancellationToken);
        var content = await getPdfContent.HandleAsync(new GetPdfContentQuery(userId, place), cancellationToken);
        if (content is null)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        await recordAudit.HandleAsync(
            new RecordAuditCommand(userId, AuditAction.PagesExported, Place.FullName, "PDF"), cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        return new JsonResult(new
        {
            FileName = $"{Slug.From(content.Name, "export")}.pdf",
            content.Name,
            content.IsPage,
            content.Items,
        });
    }

    // Null unless the address has exactly one of the two.
    private AccessPlace? GetPlace() => (SpaceId, ItemId) switch
    {
        ({ } space, null) => AccessPlace.ForSpace(space),
        (null, { } item) => AccessPlace.ForNode(item),
        _ => null,
    };
}
