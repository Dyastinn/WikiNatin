using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Sections;

public class RenameModel(
    RequireAccessHandler requireAccess, GetSectionHandler getSection, RenameSectionHandler renameSection) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public long Id { get; set; }

    [BindProperty]
    public SectionForm Form { get; set; } = new();

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(UserId, AccessPlace.ForNode(Id), AccessLevel.Edit), cancellationToken);
        var section = await getSection.HandleAsync(new GetSectionQuery(Id, UserId), cancellationToken);
        if (section is null)
        {
            return NotFound();
        }

        Form = new SectionForm { Name = section.Title };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (!await renameSection.HandleAsync(new RenameSectionCommand(Id, Form.Name!, UserId), cancellationToken))
        {
            return NotFound();
        }

        this.ShowMessage("Sections.Renamed");
        return RedirectToPage("/Sections/View/View", new { id = Id });
    }
}
