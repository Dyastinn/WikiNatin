using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Features.Spaces;
using WikiNatin.Web.Features.Templates;

namespace WikiNatin.Web.Features.Styleguide;

// Shows every component. Development only (D11).
public class IndexModel(IWebHostEnvironment environment) : PageModel
{
    public string? Sample { get; }

    public IReadOnlyList<PageHeading> Headings { get; } = [new("h-a", "IT", 1), new("h-b", "IT", 2), new("h-c", "IT", 3)];

    public string SampleName { get; } = "IT";

    [Required]
    public string? RequiredSample { get; }

    public IReadOnlyList<TextPart> Highlight { get; } = [new("Reset the ", false), new("router", true)];

    public bool IsChecked { get; } = true;

    // An open section with the current page in it, and a closed section.
    public TreeLevel Tree { get; } = new(1, null, [
        new TreeItem(1, NodeKind.Section, "Wi-Fi", true, AccessLevel.Manage, new TreeLevel(
            1, 1, [new TreeItem(2, NodeKind.Page, "Reset", false, AccessLevel.Manage)], true)),
        new TreeItem(3, NodeKind.Section, "Zones", false, AccessLevel.Manage),
    ], false);

    // The second section is one the user can't open.
    public InsideList Inside { get; } = new([
        new InsideItem(1, NodeKind.Section, "Wi-Fi", true, true, [new InsideItem(2, NodeKind.Page, "Reset", false, true, [])]),
        new InsideItem(3, NodeKind.Section, "Zones", false, false, [new InsideItem(4, NodeKind.Page, "Guests", false, true, [])]),
    ], 12);

    public PictureField Picture { get; } = new(new UploadLimits(20, 100, ["png", "jpg"]));

    public CountedList Numbers { get; } = new CountedList<string>([], 5, 25, 230);

    public IReadOnlyList<ListedItem> Listed { get; } =
    [
        new(4, NodeKind.Section, "Printers", false, ["Network", "Hardware"],
            new LastEdit(DateTimeOffset.UnixEpoch, new Person(1, "Ana"))),
    ];

    public IReadOnlyList<DraftSummary> Drafts { get; } =
    [
        new(DraftPlace.ForPage(1), "Reset", ["Network", "Wi-Fi"], DateTimeOffset.UnixEpoch),
        new(DraftPlace.ForNewPage(1, null), "", ["Network"], DateTimeOffset.UnixEpoch),
    ];

    public TemplateChoice Templates { get; } = new(
        [new(1, "Guide", DateTimeOffset.UnixEpoch), new(2, "Problem", DateTimeOffset.UnixEpoch)],
        new Dictionary<long, string> { [1] = "#", [2] = "#" },
        1);

    public IReadOnlyList<RoleAccess> Access { get; } =
    [
        new(1, Role.Admin, 1, AccessLevel.Manage, []),
        new(2, "IT", 4, AccessLevel.Edit, [
            new AccessSource(AccessLevel.Edit, true, null, 1, "Wi-Fi", true),
            new AccessSource(AccessLevel.View, false, 1, null, "Network", false),
        ]),
    ];

    public IActionResult OnGet() => environment.IsDevelopment() ? Page() : NotFound();
}
