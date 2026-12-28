using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace WikiNatin.Web.Features.Files;

public static class FileServices
{
    // Room for the rest of the form next to the file.
    private const long FormBytes = 1024 * 1024;

    public static IServiceCollection AddFiles(this IServiceCollection services)
    {
        services.AddOptions<FileSettings>().BindConfiguration("Files").ValidateDataAnnotations().ValidateOnStart();

        // For the whole request, see UseUploadLimit.
        services.AddOptions<FormOptions>().Configure<IOptions<FileSettings>>((form, files) =>
            form.MultipartBodyLengthLimit = files.Value.MaxMegabytes * FileSize.Megabyte + FormBytes);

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

    // Bigger requests are cut off while they arrive, before anything is kept. Set on each request, because that is the same
    // for every web server. The limit that the server has by itself stays when it is higher.
    public static WebApplication UseUploadLimit(this WebApplication app)
    {
        var limit = app.Services.GetRequiredService<IOptions<FileSettings>>().Value.MaxMegabytes * FileSize.Megabyte + FormBytes;
        app.Use((context, next) =>
        {
            var request = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (request is { IsReadOnly: false } && request.MaxRequestBodySize < limit)
            {
                request.MaxRequestBodySize = limit;
            }

            return next(context);
        });
        return app;
    }
}
