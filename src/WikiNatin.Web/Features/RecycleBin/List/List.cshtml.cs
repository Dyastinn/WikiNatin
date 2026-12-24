using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.RecycleBin;

// Only an Admin can open this page (Program.cs), because it names things from every place, also private ones.
public class ListModel(
    ListDeletedHandler listDeleted,
    RestoreHandler restore,
    GetRecycleBinSettingsHandler getSettings,
    SaveRecycleBinSettingsHandler saveSettings) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Words { get; set; }

    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // How many rows: 10, 25, 50, 100 or all.
    [BindProperty(SupportsGet = true)]
    public string? Size { get; set; }

    public CountedList<DeletedItem> Items { get; private set; } = null!;

    public bool IsPlaceDeleted { get; private set; }

    public int KeepDays { get; private set; }

    // A shorter time that waits for a yes, and how many items it deletes for good.
    public (int Days, int Count)? Asked { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Items = await listDeleted.HandleAsync(new ListDeletedQuery(Words, PageNumber, TableSize.Parse(Size)), cancellationToken);
        KeepDays = await getSettings.HandleAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostKeepAsync(int days, bool confirmed, CancellationToken cancellationToken)
    {
        var result = await saveSettings.HandleAsync(
            new SaveRecycleBinSettingsCommand(days, confirmed, User.GetUserId()!.Value), cancellationToken);
        if (result is null)
        {
            return BadRequest();
        }

        if (!result.IsSaved)
        {
            Asked = (days, result.ExpiredCount);
            await OnGetAsync(cancellationToken);
            return Page();
        }

        this.ShowMessage("RecycleBin.KeepSaved");
        return RedirectToPage("/RecycleBin/List/List");
    }

    public async Task<IActionResult> OnPostRestoreAsync(long id, bool isSpace, CancellationToken cancellationToken)
    {
        var result = await restore.HandleAsync(new RestoreCommand(id, isSpace, User.GetUserId()!.Value), cancellationToken);
        switch (result)
        {
            case RestoreResult.NotFound:
                return NotFound();
            case RestoreResult.PlaceIsDeleted:
                IsPlaceDeleted = true;
                await OnGetAsync(cancellationToken);
                return Page();
            default:
                this.ShowMessage("RecycleBin.Restored");
                return RedirectToPage(result switch
                {
                    RestoreResult.Space => "/Spaces/View/View",
                    RestoreResult.Section => "/Sections/View/View",
                    _ => "/Pages/View/View",
                }, new { id });
        }
    }
}
