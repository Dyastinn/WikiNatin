using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Templates;

// Only an Admin can open this page (Program.cs), because everyone who writes pages then sees the text.
public class SaveModel(GetPageTextHandler getText, SaveTemplateHandler saveTemplate, IStringLocalizer text) : PageModel
{
    [BindProperty]
    public TemplateForm Form { get; set; } = new();

    public long PageId { get; private set; }

    public string PageTitle { get; private set; } = "";

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var result = await ShowAsync(id, cancellationToken);
        Form = new TemplateForm { Name = PageTitle.Length <= 100 ? PageTitle : null };
        return result;
    }

    public async Task<IActionResult> OnPostAsync(long id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return await ShowAsync(id, cancellationToken);
        }

        switch (await saveTemplate.HandleAsync(new SaveTemplateCommand(id, Form.Name!, UserId), cancellationToken))
        {
            case SaveTemplateResult.Saved:
                this.ShowMessage("Templates.Saved");
                return RedirectToPage("/Templates/List/List");
            case SaveTemplateResult.TooMany:
                ModelState.AddModelError("Form.Name", text["Templates.TooMany", SaveTemplateHandler.MaxTemplates]);
                return await ShowAsync(id, cancellationToken);
            default:
                return NotFound();
        }
    }

    private async Task<IActionResult> ShowAsync(long id, CancellationToken cancellationToken)
    {
        var page = await getText.HandleAsync(new GetPageTextQuery(id, UserId), cancellationToken);
        if (page is null)
        {
            return NotFound();
        }

        PageId = id;
        PageTitle = page.Title;
        return Page();
    }
}
