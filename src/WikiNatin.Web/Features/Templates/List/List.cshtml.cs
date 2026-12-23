using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Templates;

// Only an Admin can open this page (Program.cs).
public class ListModel(ListTemplatesHandler listTemplates, DeleteTemplateHandler deleteTemplate) : PageModel
{
    public IReadOnlyList<TemplateSummary> Templates { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Templates = await listTemplates.HandleAsync(new ListTemplatesQuery(), cancellationToken);

    // Deletes the one in ?id=5.
    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!await deleteTemplate.HandleAsync(new DeleteTemplateCommand(id, User.GetUserId()!.Value), cancellationToken))
        {
            return NotFound();
        }

        this.ShowMessage("Templates.Deleted");
        return RedirectToPage("/Templates/List/List");
    }
}
