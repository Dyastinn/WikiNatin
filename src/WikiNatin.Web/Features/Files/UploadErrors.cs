using Microsoft.Extensions.Localization;

namespace WikiNatin.Web.Features.Files;

public static class UploadErrors
{
    // What to tell someone whose file was not stored.
    public static string Get(IStringLocalizer text, StoreFileStatus status, UploadLimits limits) => status switch
    {
        StoreFileStatus.Empty => text["Files.Empty"],
        StoreFileStatus.TooBig => text["Files.TooBig", limits.MaxMegabytes],
        StoreFileStatus.TypeNotAllowed => text["Files.TypeNotAllowed"],
        StoreFileStatus.TooManyPixels => text["Files.TooManyPixels"],
        StoreFileStatus.AnimatedNotAllowed => text["Files.Animated"],
        StoreFileStatus.TooManyFiles => text["Files.TooMany", limits.MaxFiles],
        StoreFileStatus.NotAnImage => text["Files.NotAnImage"],
        StoreFileStatus.Infected => text["Files.Infected"],
        StoreFileStatus.NotScanned => text["Files.NotScanned"],
        _ => text["Files.WrongContent"],
    };
}
