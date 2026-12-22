using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

public enum IconName
{
    Library,
    Plus,
}

// <wiki-icon name="Plus" /> shows wwwroot/icons/plus.svg in the color of the text around it.
[HtmlTargetElement("wiki-icon", TagStructure = TagStructure.NormalOrSelfClosing)]
public class IconTagHelper : TagHelper
{
    public IconName Name { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", $"icon icon-{Name.ToString().ToLowerInvariant()}");
        output.Attributes.SetAttribute("aria-hidden", "true");
    }
}
