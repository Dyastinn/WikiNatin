using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

public record TextPart(string Text, bool IsMatch);

// <wiki-highlight parts="..." /> shows text with the found words marked. Each part is encoded, so HTML in it shows as text.
[HtmlTargetElement("wiki-highlight", TagStructure = TagStructure.NormalOrSelfClosing)]
public class HighlightTagHelper : TagHelper
{
    public IReadOnlyList<TextPart> Parts { get; set; } = [];

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = null; // Only the text.
        output.TagMode = TagMode.StartTagAndEndTag;
        foreach (var part in Parts)
        {
            if (part.IsMatch)
            {
                output.Content.AppendHtml("<mark>").Append(part.Text).AppendHtml("</mark>");
            }
            else
            {
                output.Content.Append(part.Text);
            }
        }
    }
}
