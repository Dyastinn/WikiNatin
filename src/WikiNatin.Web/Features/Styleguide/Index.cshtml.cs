using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Sections;

namespace WikiNatin.Web.Features.Styleguide;

// Shows every component. Development only (D11).
public class IndexModel(IWebHostEnvironment environment) : PageModel
{
    public string? Sample { get; }

    public string SampleName { get; } = "IT";

    [Required]
    public string? RequiredSample { get; }

    public bool IsChecked { get; } = true;

    // An open section with the current page in it, and a closed section.
    public TreeLevel Tree { get; } = new(1, null, [
        new TreeItem(1, NodeKind.Section, "Wi-Fi", true, AccessLevel.Manage, new TreeLevel(1, 1, [new TreeItem(2, NodeKind.Page, "Reset", false, AccessLevel.Manage)], true)),
        new TreeItem(3, NodeKind.Section, "Zones", false, AccessLevel.Manage),
    ], false);

    public IReadOnlyList<SharedItem> Shared { get; } = [new(4, NodeKind.Section, "Printers", false, ["Network", "Hardware"])];

    public IActionResult OnGet() => environment.IsDevelopment() ? Page() : NotFound();
}
