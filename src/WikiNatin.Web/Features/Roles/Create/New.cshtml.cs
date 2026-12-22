using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Roles;

public class NewModel(CreateRoleHandler createRole, IStringLocalizer text) : PageModel
{
    [BindProperty]
    public RoleForm Form { get; set; } = new();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var id = await createRole.HandleAsync(new CreateRoleCommand(Form.Name!, Form.Description, User.GetUserId()!.Value));
        if (id is null)
        {
            ModelState.AddModelError("Form.Name", text["Roles.NameTaken"]);
            return Page();
        }

        this.ShowMessage("Roles.Created");
        return RedirectToPage("/Roles/View/View", new { id });
    }
}
