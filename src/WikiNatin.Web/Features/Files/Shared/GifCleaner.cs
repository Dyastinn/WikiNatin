namespace WikiNatin.Web.Features.Files;

// Copies only the parts of a GIF that are needed to show it, and leaves out comments, other data, and what comes
// after its end.
public static class GifCleaner
{
    private const byte Extension = 0x21;
    private const byte Timing = 0xF9;
    private const byte Application = 0xFF;
    private const byte Image = 0x2C;
    private const byte End = 0x3B;

    // Null when it isn't a complete GIF.
    public static byte[]? Clean(ReadOnlySpan<byte> gif)
    {
        if (gif.Length < 13 || !(gif.StartsWith("GIF89a"u8) || gif.StartsWith("GIF87a"u8)))
        {
            return null;
        }

        var result = new List<byte>(gif.Length);
        var at = 13 + GetColorsLength(gif[10]);
        if (at > gif.Length)
        {
            return null;
        }

        result.AddRange(gif[..at]);
        while (at < gif.Length)
        {
            var start = at;
            switch (gif[at])
            {
                case End:
                    result.Add(End);
                    return [.. result];

                case Extension when at + 2 < gif.Length:
                    var label = gif[at + 1];
                    at = SkipBlocks(gif, at + 2);
                    if (at < 0)
                    {
                        return null;
                    }

                    if (label == Timing)
                    {
                        result.AddRange(gif[start..at]);
                    }
                    else if (label == Application && gif[(start + 2)..at].StartsWith("\u000bNETSCAPE2.0\u0003\u0001"u8) && at - start >= 19)
                    {
                        // How often it repeats, and nothing after that.
                        result.AddRange(gif[start..(start + 18)]);
                        result.Add(0);
                    }

                    break;

                case Image when at + 10 < gif.Length:
                    at = SkipBlocks(gif, at + 10 + GetColorsLength(gif[at + 9]) + 1);
                    if (at < 0)
                    {
                        return null;
                    }

                    result.AddRange(gif[start..at]);
                    break;

                default:
                    return null;
            }
        }

        return null;
    }

    private static int GetColorsLength(byte flags) => (flags & 0x80) == 0 ? 0 : 3 << ((flags & 7) + 1);

    // Data is in blocks that start with their length. One of length 0 ends them. -1 when the file ends too early.
    private static int SkipBlocks(ReadOnlySpan<byte> gif, int at)
    {
        while (at < gif.Length)
        {
            if (gif[at] == 0)
            {
                return at + 1;
            }

            at += gif[at] + 1;
        }

        return -1;
    }
}
