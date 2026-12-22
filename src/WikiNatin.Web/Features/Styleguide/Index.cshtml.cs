using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WikiNatin.Web.Features.Styleguide;

// Shows every component. Development only (D11).
public class IndexModel(IWebHostEnvironment environment) : PageModel
{
    public string? Sample { get; }

    [Required]
    public string? RequiredSample { get; }

    public IActionResult OnGet() => environment.IsDevelopment() ? Page() : NotFound();
}
