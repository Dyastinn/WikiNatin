using System.Globalization;

namespace WikiNatin.Web.Features.Shared;

// Someone who wrote something, as others see them.
public record Person(long Id, string Name, long? PictureId = null)
{
    // 1 to 8 (components.css). It comes from the id, so a person always keeps their color.
    public long Color => Id % 8 + 1;

    // The first letter as people see it. That can be more than one char.
    public string Initial => StringInfo.GetNextTextElement(Name).ToUpper(CultureInfo.CurrentCulture);
}
