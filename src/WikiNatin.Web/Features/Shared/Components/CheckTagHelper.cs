using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

// <wiki-check for="IsRemembered" label="Stay signed in" /> is a checkbox with its label.
[HtmlTargetElement("wiki-check", TagStructure = TagStructure.NormalOrSelfClosing)]
public class CheckTagHelper(IHtmlGenerator html) : TagHelper
{
    public required ModelExpression For { get; set; }

    public required string Label { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public required ViewContext ViewContext { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "label";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "check");
        output.Content.AppendHtml(html.GenerateCheckBox(
            ViewContext, For.ModelExplorer, For.Name, isChecked: null, htmlAttributes: null));
        output.Content.Append(Label);
    }
}
