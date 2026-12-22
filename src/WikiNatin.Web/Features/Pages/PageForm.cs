using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Pages;

// What a person fills in to write a page. Error messages are names in PagesText.resx.
public class PageForm
{
    [Required(ErrorMessage = "Pages.TitleRequired")]
    [StringLength(200, ErrorMessage = "Pages.TitleTooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Title { get; set; }

    [StringLength(500_000, ErrorMessage = "Pages.ContentTooLong")]
    public string? Html { get; set; }
}
