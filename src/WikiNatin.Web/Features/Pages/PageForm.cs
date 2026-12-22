using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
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

    // A draft has the same limits as a page, but it can be without a title.
    public static bool IsValidDraft(ModelStateDictionary state, string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            state.Remove("Form.Title");
        }

        return state.IsValid;
    }
}
