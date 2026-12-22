using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Search;

// Only an Admin can open this page (Program.cs).
public class VariantsModel(
    GetVariantsHandler getVariants, SaveVariantsHandler saveVariants, IStringLocalizer text) : PageModel
{
    [BindProperty]
    public VariantsForm Form { get; set; } = new();

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Form = new VariantsForm { Groups = await getVariants.HandleAsync(new GetVariantsQuery(), cancellationToken) };

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await saveVariants.HandleAsync(
            new SaveVariantsCommand(Form.Groups, User.GetUserId()!.Value), cancellationToken);
        if (result.Status != SaveVariantsStatus.Saved)
        {
            ModelState.AddModelError("Form.Groups", result.Status switch
            {
                SaveVariantsStatus.TooManyGroups => text["Search.TooManyGroups", SaveVariantsHandler.MaxGroups],
                SaveVariantsStatus.TooManyWords => text["Search.TooManyWords", result.Problem!, SaveVariantsHandler.MaxWords],
                SaveVariantsStatus.OneWord => text["Search.OneWord", result.Problem!],
                _ => text["Search.WordNotValid", result.Problem!],
            });
            return Page();
        }

        this.ShowMessage("Search.VariantsSaved");
        return RedirectToPage("/Search/Variants/Variants");
    }
}
