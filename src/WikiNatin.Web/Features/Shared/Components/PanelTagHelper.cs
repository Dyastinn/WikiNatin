using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

// <wiki-panel> is a bordered box that groups related content.
[HtmlTargetElement("wiki-panel")]
public class PanelTagHelper : TagHelper
{
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "section";
        output.Attributes.SetAttribute("class", "panel");
    }
}
