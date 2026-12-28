using WikiNatin.Web.Features.Search;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Tests;

public class HeadlineTests
{
    [Fact]
    public void Found_words_are_apart_from_the_rest()
    {
        Assert.Equal(
            [new TextPart("Reset the ", false), new TextPart("router", true), new TextPart(" now", false)],
            Headline.Read("Reset the \uE004router\uE005 now"));
        Assert.Equal([new TextPart("a", true), new TextPart("b", true)], Headline.Read("\uE004a\uE005\uE004b\uE005"));
        Assert.Equal([new TextPart("nothing", false)], Headline.Read("nothing"));
        Assert.Empty(Headline.Read(""));
    }

    [Fact]
    public void Hidden_characters_come_back()
    {
        Assert.Equal([new TextPart("<b> C:\\a/b", false)], Headline.Read("\uE002b\uE003 C:\uE001a\uE000b"));
    }
}
