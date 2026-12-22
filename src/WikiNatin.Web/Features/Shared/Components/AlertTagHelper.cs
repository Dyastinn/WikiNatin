using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

public enum AlertKind
{
    Success,
    Error,
}

// <wiki-alert kind="Error"> is a short message about how something went.
[HtmlTargetElement("wiki-alert")]
public class AlertTagHelper : TagHelper
{
    public AlertKind Kind { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "div";
        output.Attributes.SetAttribute("class", Kind == AlertKind.Error ? "alert alert-error" : "alert alert-success");
        output.Attributes.SetAttribute("role", Kind == AlertKind.Error ? "alert" : "status");
    }
}
