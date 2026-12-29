using AngleSharp.Dom;
using AngleSharp.Html.Dom;

namespace WikiNatin.GuideSite;

// A guest sees all buttons and forms of the app, but there is no server behind them. So they are gray and do nothing.
// Only the choice between light and dark works, by guide.js.
public static class GuestView
{
    private const string Why = "Only works in your own WikiNatin";

    // hasPage says whether a link leads to a page of the site.
    public static void TurnOff(IHtmlDocument document, Func<string, bool> hasPage)
    {
        // These load parts of a page from the server, and turn the button of an upload on again.
        Remove(document, "script[src*=htmx], meta[name=htmx-config], script[src*='upload.js']");

        foreach (var form in document.Forms)
        {
            // Such as the token against forged forms.
            Remove(form, "input[type=hidden]");
            form.RemoveAttribute("action");
            form.RemoveAttribute("method");
            if (form.QuerySelector("select[name=theme]") is null)
            {
                TurnOffFields(form);
            }
        }

        // Not in a text: a wrong link there is a mistake, and SiteWriter stops at it.
        foreach (var link in document.QuerySelectorAll("a[href^='/']").Where(link => link.Closest(".prose") is null && !hasPage(link.GetAttribute("href")!)))
        {
            link.RemoveAttribute("href");
            link.SetAttribute("aria-disabled", "true");
            link.SetAttribute("title", Why);
        }
    }

    private static void TurnOffFields(IHtmlFormElement form)
    {
        foreach (var field in form.QuerySelectorAll("button, input, select, textarea"))
        {
            field.SetAttribute("disabled", "");
            field.SetAttribute("title", Why);
        }
    }

    private static void Remove(IParentNode place, string selector)
    {
        foreach (var element in place.QuerySelectorAll(selector))
        {
            element.Remove();
        }
    }
}
