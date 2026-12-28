using SkiaSharp;

namespace WikiNatin.Web.Features.Files;

public enum ImageProblem
{
    None,
    NotAnImage,
    TooManyPixels,
    Animated,
}

// Reads an image and saves it again (OWASP File Upload). That leaves out what photos carry along, such as where they
// were taken, and anything hidden behind the image.
public static class ImageCleaner
{
    // A small file can hold a huge image that would fill the memory. This is above what phones make.
    private const long MaxPixels = 60_000_000;
    private const int Quality = 90;

    // An open image can take 240 MB, so only a few at the same moment.
    private static readonly SemaphoreSlim Slots = new(2);

    public static Task<(ImageProblem Problem, byte[] Content)> CleanAsync(
        string extension, byte[] content, CancellationToken cancellationToken) =>
        RunAsync(() => Clean(extension, content, null), cancellationToken);

    // The same, and makes it a small WebP: at most this many pixels wide and high. One that moves becomes a still image.
    public static Task<(ImageProblem Problem, byte[] Content)> ShrinkAsync(
        string extension, byte[] content, int maxSide, CancellationToken cancellationToken) =>
        RunAsync(() => Clean(extension, content, maxSide), cancellationToken);

    private static async Task<(ImageProblem, byte[])> RunAsync(
        Func<(ImageProblem, byte[])> clean, CancellationToken cancellationToken)
    {
        await Slots.WaitAsync(cancellationToken);
        try
        {
            return await Task.Run(clean, cancellationToken);
        }
        finally
        {
            Slots.Release();
        }
    }

    private static (ImageProblem, byte[]) Clean(string extension, byte[] content, int? maxSide)
    {
        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.EncodedFormat != GetFormat(extension))
        {
            return (ImageProblem.NotAnImage, []);
        }

        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels)
        {
            return (ImageProblem.TooManyPixels, []);
        }

        var info = new SKImageInfo(
            codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        using var image = new SKBitmap(info);
        if (codec.GetPixels(info, image.GetPixels()) != SKCodecResult.Success)
        {
            return (ImageProblem.NotAnImage, []);
        }

        if (maxSide is not null)
        {
            using var standing = Turn(image, codec.EncodedOrigin);
            return Shrink(standing ?? image, maxSide.Value);
        }

        // Saving a GIF as one image would stop its animation, so its blocks are copied instead.
        if (codec.EncodedFormat == SKEncodedImageFormat.Gif)
        {
            var gif = GifCleaner.Clean(content);
            return gif is null ? (ImageProblem.NotAnImage, []) : (ImageProblem.None, gif);
        }

        if (codec.FrameCount > 1)
        {
            return (ImageProblem.Animated, []);
        }

        using var upright = Turn(image, codec.EncodedOrigin);
        using var saved = (upright ?? image).Encode(codec.EncodedFormat, Quality);
        return saved is null ? (ImageProblem.NotAnImage, []) : (ImageProblem.None, saved.ToArray());
    }

    private static (ImageProblem, byte[]) Shrink(SKBitmap image, int maxSide)
    {
        var scale = Math.Min(1f, (float)maxSide / Math.Max(image.Width, image.Height));
        var size = image.Info.WithSize(
            Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)));
        using var small = image.Resize(size, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var saved = small?.Encode(SKEncodedImageFormat.Webp, Quality);
        return saved is null ? (ImageProblem.NotAnImage, []) : (ImageProblem.None, saved.ToArray());
    }

    private static SKEncodedImageFormat GetFormat(string extension) => extension switch
    {
        "png" => SKEncodedImageFormat.Png,
        "gif" => SKEncodedImageFormat.Gif,
        "webp" => SKEncodedImageFormat.Webp,
        _ => SKEncodedImageFormat.Jpeg,
    };

    // Phones save a photo as the camera was held, with a note how to turn it. That note is left out too, so turn it here.
    // Null when it is upright already.
    private static SKBitmap? Turn(SKBitmap image, SKEncodedOrigin origin)
    {
        float w = image.Width, h = image.Height;
        SKMatrix? turn = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => null,
        };
        if (turn is null)
        {
            return null;
        }

        var isSideways = origin >= SKEncodedOrigin.LeftTop;
        var turned = new SKBitmap(isSideways
            ? image.Info.WithSize(image.Height, image.Width)
            : image.Info);
        using var canvas = new SKCanvas(turned);
        canvas.SetMatrix(turn.Value);
        canvas.DrawBitmap(image, 0, 0, SKSamplingOptions.Default);
        return turned;
    }
}
