using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Files;

public class DeleteModel(
    RequireAccessHandler requireAccess, ListFilesHandler listFiles, DeleteFileHandler deleteFile) : PageModel
{
    public long PageId { get; private set; }

    public FileSummary Details { get; private set; } = null!;

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long id, long file, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNode(id), AccessLevel.Edit), cancellationToken);
        var details = (await listFiles.HandleAsync(new ListFilesQuery(id, UserId), cancellationToken))
            .SingleOrDefault(item => item.Id == file);
        if (details is null)
        {
            return NotFound();
        }

        PageId = id;
        Details = details;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(long id, long file, CancellationToken cancellationToken)
    {
        if (!await deleteFile.HandleAsync(new DeleteFileCommand(id, file, UserId), cancellationToken))
        {
            return NotFound();
        }

        this.ShowMessage("Files.Deleted");
        return RedirectToPage("/Pages/View/View", new { id });
    }
}
