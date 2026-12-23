using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Audit;

// Only an Admin can open this page and its export (Program.cs). There is no way to change or delete an entry.
public class EntriesModel(
    ListAuditHandler listAudit,
    ExportAuditHandler exportAudit,
    RecordAuditHandler recordAudit,
    GetAuditSettingsHandler getSettings,
    SaveAuditSettingsHandler saveSettings) : PageModel
{
    // Which actions, as ?show=access (AuditGroups). Anything else shows all.
    [BindProperty(SupportsGet = true, Name = "show")]
    public string? Show { get; set; }

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Words { get; set; }

    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // How many rows: 10, 25, 50, 100 or all.
    [BindProperty(SupportsGet = true)]
    public string? Size { get; set; }

    public CountedList<AuditSummary> Entries { get; private set; } = null!;

    public int KeepYears { get; private set; }

    private long UserId => User.GetUserId()!.Value;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var actions = AuditGroups.All.GetValueOrDefault(Show ?? "");
        Show = actions is null ? null : Show;
        Entries = await listAudit.HandleAsync(
            new ListAuditQuery(actions, Words, PageNumber, TableSize.Parse(Size)), cancellationToken);
        KeepYears = await getSettings.HandleAsync(cancellationToken);
    }

    public async Task<IActionResult> OnGetExportAsync(CancellationToken cancellationToken)
    {
        var csv = await exportAudit.HandleAsync(new ExportAuditQuery(), cancellationToken);
        await recordAudit.HandleAsync(new RecordAuditCommand(UserId, AuditAction.AuditExported, ""), cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        return File(csv, CsvFile.ContentType, $"audit-log-{DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.csv");
    }

    public async Task<IActionResult> OnPostKeepAsync(int years, CancellationToken cancellationToken)
    {
        if (!await saveSettings.HandleAsync(new SaveAuditSettingsCommand(years, UserId), cancellationToken))
        {
            return BadRequest();
        }

        this.ShowMessage("Audit.KeepSaved");
        return RedirectToPage("/Audit/Entries/Entries");
    }
}
