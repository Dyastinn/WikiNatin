using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

public enum AlertKind
{
    Success,
    Error,

    // Something to know before starting. Not the result of an action.
    Warning,
}

// <wiki-alert kind="Error"> is a short message that has to be noticed.
[HtmlTargetElement("wiki-alert")]
public class AlertTagHelper : TagHelper
{
    public AlertKind Kind { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "div";
        output.Attributes.SetAttribute("class", $"alert alert-{Kind.ToString().ToLowerInvariant()}");
        output.Attributes.SetAttribute("role", Kind switch
        {
            AlertKind.Error => "alert",
            AlertKind.Success => "status",
            _ => "note",
        });
    }
}
