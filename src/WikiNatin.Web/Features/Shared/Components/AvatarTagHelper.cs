using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

// <wiki-avatar person="..." /> shows someone's picture, or else their initial on their color. Screen readers skip it,
// so write the name next to it. Shows nothing when the person is not known.
[HtmlTargetElement("wiki-avatar", TagStructure = TagStructure.NormalOrSelfClosing)]
public class AvatarTagHelper(IUrlHelperFactory urls) : TagHelper
{
    public Person? Person { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public required ViewContext ViewContext { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (Person is null)
        {
            output.SuppressOutput();
            return;
        }

        output.Attributes.SetAttribute("class", $"avatar cover-{Person.Color}");
        if (Person.PictureId is null)
        {
            output.TagName = "span";
            output.TagMode = TagMode.StartTagAndEndTag;
            output.Attributes.SetAttribute("aria-hidden", "true");
            output.Content.SetContent(Person.Initial);
            return;
        }

        output.TagName = "img";
        output.TagMode = TagMode.StartTagOnly;
        output.Attributes.SetAttribute("loading", "lazy");
        output.Attributes.SetAttribute("alt", "");
        output.Attributes.SetAttribute(
            "src", urls.GetUrlHelper(ViewContext).Page("/Files/Download/Download", new { id = Person.PictureId }));
    }
}
