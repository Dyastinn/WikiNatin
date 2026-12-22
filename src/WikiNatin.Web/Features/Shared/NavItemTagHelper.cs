using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

// <a wiki-nav-item="true"> is a link in the side menu. "true" marks the place the reader is in.
[HtmlTargetElement("a", Attributes = "wiki-nav-item")]
public class NavItemTagHelper : TagHelper
{
    [HtmlAttributeName("wiki-nav-item")]
    public bool IsActive { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.SetAttribute("class", "nav-item");
        if (IsActive)
        {
            output.Attributes.SetAttribute("aria-current", "true");
        }
    }
}
