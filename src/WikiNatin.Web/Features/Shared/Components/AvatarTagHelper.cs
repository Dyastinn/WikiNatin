using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

// <wiki-avatar person="..." /> shows someone's initial on their color. Screen readers skip it, so write the name
// next to it. Shows nothing when the person is not known.
[HtmlTargetElement("wiki-avatar", TagStructure = TagStructure.NormalOrSelfClosing)]
public class AvatarTagHelper : TagHelper
{
    public Person? Person { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (Person is null)
        {
            output.SuppressOutput();
            return;
        }

        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", $"avatar cover-{Person.Color}");
        output.Attributes.SetAttribute("aria-hidden", "true");
        output.Content.SetContent(Person.Initial);
    }
}
