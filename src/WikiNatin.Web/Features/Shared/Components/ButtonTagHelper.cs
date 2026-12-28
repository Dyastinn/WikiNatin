using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

public enum ButtonKind
{
    Primary,
    Secondary,
    Danger,
    Link,

    // In the Actions panel, right of the content.
    Action,
}

// <button wiki-button="Primary"> or <a wiki-button="Link">.
[HtmlTargetElement("button", Attributes = "wiki-button")]
[HtmlTargetElement("a", Attributes = "wiki-button")]
[HtmlTargetElement("summary", Attributes = "wiki-button")]
public class ButtonTagHelper : TagHelper
{
    [HtmlAttributeName("wiki-button")]
    public ButtonKind Kind { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output) =>
        output.Attributes.SetAttribute("class", $"button button-{Kind.ToString().ToLowerInvariant()}");
}
