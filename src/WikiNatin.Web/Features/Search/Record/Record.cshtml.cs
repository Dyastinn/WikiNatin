using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Search;

// Only an Admin can open this page and its export (Program.cs), because people type all kinds of things in a search box.
public class RecordModel(
    ListSearchesHandler listSearches,
    ExportSearchesHandler exportSearches,
    DeleteSearchHandler deleteSearch,
    RecordAuditHandler recordAudit) : PageModel
{
    // Which searches, as ?show=notopened. Anything else shows all.
    [BindProperty(SupportsGet = true, Name = "show")]
    public string? Show { get; set; }

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Words { get; set; }

    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // How many rows: 10, 25, 50, 100 or all.
    [BindProperty(SupportsGet = true)]
    public string? Size { get; set; }

    public CountedList<SearchSummary> Searches { get; private set; } = null!;

    private long UserId => User.GetUserId()!.Value;

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        SearchOutcome? outcome = Show switch
        {
            "nothing" => SearchOutcome.Nothing,
            "notopened" => SearchOutcome.NotOpened,
            "opened" => SearchOutcome.Opened,
            _ => null,
        };
        Show = outcome is null ? null : Show;
        Searches = await listSearches.HandleAsync(
            new ListSearchesQuery(outcome, Words, PageNumber, TableSize.Parse(Size)), cancellationToken);
    }

    public async Task<IActionResult> OnGetExportAsync(CancellationToken cancellationToken)
    {
        var csv = await exportSearches.HandleAsync(new ExportSearchesQuery(UserId), cancellationToken);
        await recordAudit.HandleAsync(new RecordAuditCommand(UserId, AuditAction.SearchesExported, ""), cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        return File(csv, CsvFile.ContentType, $"searches-{DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.csv");
    }

    // The words are from the hidden field of the row.
    public async Task<IActionResult> OnPostAsync([FromForm(Name = "Words")] string? searched, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(searched) || searched.Contains('\0'))
        {
            return NotFound();
        }

        await deleteSearch.HandleAsync(new DeleteSearchCommand(searched, UserId), cancellationToken);
        this.ShowMessage("Search.RecordDeleted");
        return RedirectToPage("/Search/Record/Record", new { show = Show });
    }
}
