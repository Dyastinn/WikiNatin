using System.Globalization;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

// <wiki-time value="..." /> shows a moment. The server doesn't know where the person is,
// so it writes UTC and local-time.js changes it to their own time.
// With day="true" it shows only the day.
// With relative="true" it becomes "2 hours ago", with the full time when you point at it.
[HtmlTargetElement("wiki-time", TagStructure = TagStructure.NormalOrSelfClosing)]
public class TimeTagHelper : TagHelper
{
    public DateTimeOffset Value { get; set; }

    public bool Relative { get; set; }

    public bool Day { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "time";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("datetime", Value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture));
        if (Relative)
        {
            output.Attributes.SetAttribute("data-relative", "");
        }

        if (Day)
        {
            output.Attributes.SetAttribute("data-day", "");
        }

        output.Content.SetContent(
            Value.UtcDateTime.ToString(Day ? "d MMMM yyyy" : "d MMMM yyyy, HH:mm 'UTC'", CultureInfo.CurrentCulture));
    }
}
