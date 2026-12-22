using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

// <wiki-field for="Name" label="Name" /> is a label, a text box and its error message.
// A field marked [Required] in its form gets a red * after the label.
[HtmlTargetElement("wiki-field", TagStructure = TagStructure.NormalOrSelfClosing)]
public class FieldTagHelper(IHtmlGenerator html) : TagHelper
{
    private const int MultilineRows = 4;

    public required ModelExpression For { get; set; }

    public required string Label { get; set; }

    public bool Multiline { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public required ViewContext ViewContext { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var errorId = TagBuilder.CreateSanitizedId(ViewContext.ViewData.TemplateInfo.GetFullHtmlFieldName(For.Name), "_") + "_error";
        var attributes = new Dictionary<string, object> { ["class"] = "field-input", ["aria-describedby"] = errorId };

        var label = html.GenerateLabel(ViewContext, For.ModelExplorer, For.Name, Label, htmlAttributes: null);

        if (For.Metadata.IsRequired)
        {
            // Screen readers announce aria-required, so they skip the star.
            attributes["aria-required"] = "true";
            label.InnerHtml.AppendHtml(" <span class=\"field-required\" aria-hidden=\"true\">*</span>");
        }

        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "field");
        output.Content.AppendHtml(label);
        output.Content.AppendHtml(Multiline
            ? html.GenerateTextArea(ViewContext, For.ModelExplorer, For.Name, MultilineRows, columns: 0, attributes)
            : html.GenerateTextBox(ViewContext, For.ModelExplorer, For.Name, For.Model, format: null, attributes));
        output.Content.AppendHtml(html.GenerateValidationMessage(
            ViewContext, For.ModelExplorer, For.Name, message: null, tag: "span", new { id = errorId, @class = "field-error" }));
    }
}
