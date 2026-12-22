using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

// <wiki-field for="Name" label="Name" /> is a label, a text box and its error message.
// A field marked [Required] in its form gets a red * after the label. [EmailAddress] and [DataType(DataType.Password)]
// give it the right keyboard, or hide what is typed. A number also gets the right keyboard.
[HtmlTargetElement("wiki-field", TagStructure = TagStructure.NormalOrSelfClosing)]
public class FieldTagHelper(IHtmlGenerator html) : TagHelper
{
    public required ModelExpression For { get; set; }

    public required string Label { get; set; }

    public bool Multiline { get; set; }

    // How many lines a multiline field shows.
    public int Rows { get; set; } = 4;

    // A short rule under the field.
    public string? Hint { get; set; }

    // What a password manager may fill in, such as "username".
    public string? Autocomplete { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public required ViewContext ViewContext { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var id = TagBuilder.CreateSanitizedId(ViewContext.ViewData.TemplateInfo.GetFullHtmlFieldName(For.Name), "_");
        var errorId = id + "_error";
        var hintId = id + "_hint";
        var attributes = new Dictionary<string, object>
        {
            ["class"] = "field-input",
            ["aria-describedby"] = Hint is null ? errorId : $"{hintId} {errorId}",
        };
        if (Autocomplete is not null)
        {
            attributes["autocomplete"] = Autocomplete;
        }

        if (For.Metadata.DataTypeName == nameof(DataType.EmailAddress))
        {
            attributes["type"] = "email";
        }

        if (For.Metadata.UnderlyingOrModelType == typeof(int))
        {
            attributes["inputmode"] = "numeric";
        }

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
        output.Content.AppendHtml(GenerateInput(attributes));
        if (Hint is not null)
        {
            var hint = new TagBuilder("span") { Attributes = { ["id"] = hintId, ["class"] = "field-hint" } };
            hint.InnerHtml.Append(Hint);
            output.Content.AppendHtml(hint);
        }

        output.Content.AppendHtml(html.GenerateValidationMessage(
            ViewContext, For.ModelExplorer, For.Name, message: null, tag: "span", new { id = errorId, @class = "field-error" }));
    }
    private TagBuilder GenerateInput(Dictionary<string, object> attributes)
    {
        if (Multiline)
        {
            return html.GenerateTextArea(ViewContext, For.ModelExplorer, For.Name, Rows, columns: 0, attributes);
        }

        // A password is never sent back to the browser.
        return For.Metadata.DataTypeName == nameof(DataType.Password)
            ? html.GeneratePassword(ViewContext, For.ModelExplorer, For.Name, value: null, attributes)
            : html.GenerateTextBox(ViewContext, For.ModelExplorer, For.Name, For.Model, format: null, attributes);
    }
}
