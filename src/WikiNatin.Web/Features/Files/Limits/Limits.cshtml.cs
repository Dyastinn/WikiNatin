using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Files;

public class LimitsModel(
    GetUploadLimitsHandler getLimits,
    SaveUploadLimitsHandler saveLimits,
    FileStore store,
    IOptions<FileSettings> settings,
    IStringLocalizer text) : PageModel
{
    [BindProperty]
    public LimitsForm Form { get; set; } = new();

    public int HighestMegabytes => settings.Value.MaxMegabytes;

    public string Folder => store.Folder;

    public bool CanSaveFiles => store.CanSave();

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var limits = await getLimits.HandleAsync(cancellationToken);
        Form = new LimitsForm
        {
            MaxMegabytes = limits.MaxMegabytes,
            MaxFiles = limits.MaxFiles,
            Types = string.Join(' ', limits.Types),
        };
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var command = new SaveUploadLimitsCommand(
            Form.MaxMegabytes!.Value, Form.MaxFiles!.Value, Form.Types!, User.GetUserId()!.Value);
        switch (await saveLimits.HandleAsync(command, cancellationToken))
        {
            case SaveUploadLimitsResult.SizeNotAllowed:
                ModelState.AddModelError("Form.MaxMegabytes", text["Files.SizeRange", HighestMegabytes]);
                return Page();

            case SaveUploadLimitsResult.TypesNotValid:
                ModelState.AddModelError("Form.Types", text["Files.TypesNotValid"]);
                return Page();

            default:
                this.ShowMessage("Files.LimitsSaved");
                return RedirectToPage("/Files/Limits/Limits");
        }
    }
}
