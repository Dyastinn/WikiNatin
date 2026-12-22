using SkiaSharp;
using WikiNatin.Web.Features.Files;

namespace WikiNatin.Tests;

public class FileTests
{
    [Theory]
    [InlineData("plan.pdf", "plan.pdf", "pdf")]
    [InlineData("C:\\Users\\Ana\\Plan.PDF", "Plan.PDF", "pdf")]
    [InlineData("../../etc/passwd", "passwd", "")]
    [InlineData("a:b*c?.txt", "abc.txt", "txt")]
    [InlineData("..hidden.pdf. ", "hidden.pdf", "pdf")]
    [InlineData("plan\u202Efdp.exe", "planfdp.exe", "exe")]
    [InlineData("a\0b\n.txt", "ab.txt", "txt")]
    [InlineData("..", "", "")]
    public void Name_is_safe_to_show_and_download(string name, string expected, string extension)
    {
        Assert.Equal(expected, FileName.Clean(name));
        Assert.Equal(extension, FileName.GetExtension(FileName.Clean(name)));
    }

    [Fact]
    public void Long_name_keeps_its_ending()
    {
        var name = FileName.Clean(new string('a', 300) + ".pdf");

        Assert.Equal(200, name.Length);
        Assert.EndsWith("a.pdf", name);
    }

    [Fact]
    public void List_of_types_can_be_typed_in_many_ways() =>
        Assert.Equal(["pdf", "docx", "7z"], FileType.ParseList(" PDF, .docx\r\n7z;pdf "));

    [Theory]
    [InlineData("pdf", true)]
    [InlineData("p/f", false)]
    [InlineData("\"onload", false)]
    [InlineData("ñ", false)]
    [InlineData("abcdefghijk", false)]
    public void Ending_has_only_letters_and_numbers(string text, bool expected) => Assert.Equal(expected, FileType.IsEnding(text));

    [Theory]
    [InlineData(1, "1 KB")]
    [InlineData(831_488, "812 KB")]
    [InlineData(1_500_000, "1.4 MB")]
    [InlineData(20 * 1024 * 1024, "20 MB")]
    public void Size_is_easy_to_read(long bytes, string expected) => Assert.Equal(expected, FileSize.Format(bytes));

    // Red is where the top left of the upright photo should be. The number says how the camera was held.
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(3, 1, 1)]
    [InlineData(4, 0, 1)]
    [InlineData(5, 0, 0)]
    [InlineData(6, 0, 1)]
    [InlineData(7, 1, 1)]
    [InlineData(8, 1, 0)]
    public async Task Photo_is_turned_upright(byte orientation, int redRight, int redDown)
    {
        using var image = new SKBitmap(64, 32);
        using (var canvas = new SKCanvas(image))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawRect(redRight * 32, redDown * 16, 32, 16, new SKPaint { Color = SKColors.Red });
        }

        var photo = image.Encode(SKEncodedImageFormat.Jpeg, 100).ToArray();
        byte[] details = [.. "Exif\0\0MM\0*\0\0\0\u0008\0\u0001\u0001\u0012\0\u0003\0\0\0\u0001\0"u8, orientation, 0, 0, 0, 0, 0, 0];
        byte[] content = [.. photo[..2], 0xFF, 0xE1, 0, (byte)(details.Length + 2), .. details, .. photo[2..]];

        var (problem, saved) = await ImageCleaner.CleanAsync("jpg", content, CancellationToken.None);

        Assert.Equal(ImageProblem.None, problem);
        using var upright = SKBitmap.Decode(saved);
        Assert.Equal(orientation >= 5 ? (32, 64) : (64, 32), (upright.Width, upright.Height));
        Assert.True(upright.GetPixel(4, 4).Green < 80, "The top left isn't red.");
        Assert.True(upright.GetPixel(upright.Width - 4, upright.Height - 4).Green > 200, "The bottom right isn't white.");
    }

    [Fact]
    public async Task Image_with_too_many_pixels_is_refused_before_it_is_opened()
    {
        using var small = new SKBitmap(1, 1);
        var png = small.Encode(SKEncodedImageFormat.Png, 100).ToArray();
        // The size is in bytes 16 to 23, followed by a checksum of that part.
        new byte[] { 0, 0, 0x75, 0x30, 0, 0, 0x75, 0x30 }.CopyTo(png, 16);
        BitConverter.GetBytes(GetChecksum(png.AsSpan(12, 17))).Reverse().ToArray().CopyTo(png, 29);

        Assert.Equal(ImageProblem.TooManyPixels, (await ImageCleaner.CleanAsync("png", png, CancellationToken.None)).Problem);
    }

    // Two pictures of one pixel that repeat, with a comment and something after the end.
    [Fact]
    public async Task Gif_keeps_moving_without_what_is_hidden_in_it()
    {
        byte[] picture = [0x21, 0xF9, 4, 0, 10, 0, 0, 0, 0x2C, 0, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, 0x44, 1, 0];
        byte[] start = [.. "GIF89a"u8, 1, 0, 1, 0, 0x80, 0, 0, 255, 0, 0, 0, 0, 0, 0x21, 0xFF, 11, .. "NETSCAPE2.0"u8, 3, 1, 0, 0, 0];
        byte[] clean = [.. start, .. picture, .. picture, 0x3B];
        byte[] content = [.. start, 0x21, 0xFE, 6, .. "secret"u8, 0, .. picture, .. picture, 0x3B, .. "<?php"u8];

        var (problem, saved) = await ImageCleaner.CleanAsync("gif", content, CancellationToken.None);

        Assert.Equal(ImageProblem.None, problem);
        Assert.Equal(clean, saved);
        Assert.Null(GifCleaner.Clean(content.AsSpan(0, 50)));
        for (var length = 0; length < clean.Length; length++)
        {
            Assert.Null(GifCleaner.Clean(clean.AsSpan(0, length)));
        }
    }

    private static uint GetChecksum(ReadOnlySpan<byte> bytes)
    {
        var sum = 0xFFFFFFFF;
        foreach (var value in bytes)
        {
            sum ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                sum = (sum & 1) == 1 ? (sum >> 1) ^ 0xEDB88320 : sum >> 1;
            }
        }

        return ~sum;
    }
}
