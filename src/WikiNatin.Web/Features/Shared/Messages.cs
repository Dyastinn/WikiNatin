using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WikiNatin.Web.Features.Shared;

// A short message that something worked, shown once on the page that opens next (_Layout.cshtml).
public static class Messages
{
    public const string Key = "Message";

    // The name of a text, such as "Pages.Saved".
    public static void ShowMessage(this PageModel page, string textName) => page.TempData[Key] = textName;
}
