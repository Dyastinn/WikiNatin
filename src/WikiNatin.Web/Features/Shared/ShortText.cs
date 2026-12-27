namespace WikiNatin.Web.Features.Shared;

public static class ShortText
{
    // At most this many letters. Never cuts an emoji in half, because Postgres refuses that.
    public static string Cut(string text, int length)
    {
        if (text.Length <= length)
        {
            return text;
        }

        return char.IsHighSurrogate(text[length - 1]) ? text[..(length - 1)] : text[..length];
    }
}
