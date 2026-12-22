using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Files;

// Sends a file to who can open it (ViewableFiles.cs). The only way to get one: no folder with files is open.
public class DownloadModel(GetFileHandler getFile, FileStore store, ILogger<DownloadModel> logger) : PageModel
{
    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var file = await getFile.HandleAsync(new GetFileQuery(id, User.GetUserId()!.Value), cancellationToken);
        if (file is null)
        {
            return NotFound();
        }

        var content = store.Open(file.StorageKey);
        if (content is null)
        {
            logger.LogError("File {FileId} is in the database, but not on disk.", id);
            return NotFound();
        }

        // Saved as a file, never shown as a page of ours, and nothing in it may run if a browser shows it anyway.
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox; frame-ancestors 'none'";

        // Losing access counts at once, and the file doesn't stay on a shared computer.
        Response.Headers.CacheControl = "private, no-store";
        return new FileStreamResult(content, file.ContentType) { FileDownloadName = file.Name, EnableRangeProcessing = true };
    }
}
