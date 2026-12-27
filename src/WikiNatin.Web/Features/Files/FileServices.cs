using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

namespace WikiNatin.Web.Features.Files;

public static class FileServices
{
    // Room for the rest of the form next to the file.
    private const long FormBytes = 1024 * 1024;

    public static IServiceCollection AddFiles(this IServiceCollection services)
    {
        services.AddOptions<FileSettings>().BindConfiguration("Files").ValidateDataAnnotations().ValidateOnStart();

        // Bigger requests are cut off while they arrive, before anything is kept.
        services.AddOptions<FormOptions>().Configure<IOptions<FileSettings>>((form, files) =>
            form.MultipartBodyLengthLimit = files.Value.MaxMegabytes * FileSize.Megabyte + FormBytes);
        services.AddOptions<KestrelServerOptions>().Configure<IOptions<FileSettings>>((server, files) =>
            server.Limits.MaxRequestBodySize = Math.Max(
                server.Limits.MaxRequestBodySize ?? 0, files.Value.MaxMegabytes * FileSize.Megabyte + FormBytes));

        return services
            .AddSingleton<FileStore>()
            .AddSingleton<VirusScanner>()
            .AddScoped<ListFilesHandler>()
            .AddScoped<GetFileHandler>()
            .AddScoped<ListStoredFilesHandler>()
            .AddScoped<OpenStoredFileHandler>()
            .AddScoped<StoreFileHandler>()
            .AddScoped<StorePictureHandler>()
            .AddScoped<FindUsableImagesHandler>()
            .AddScoped<FindNewFilesHandler>()
            .AddScoped<PutFilesHandler>()
            .AddScoped<RemoveFilesHandler>()
            .AddScoped<GetUploadLimitsHandler>()
            .AddScoped<SaveUploadLimitsHandler>()
            .AddScoped<DeleteUnusedFilesHandler>()
            .AddHostedService<FileCleanUpWorker>();
    }
}
