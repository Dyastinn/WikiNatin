using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;

namespace WikiNatin.Web.Infrastructure;

// Uploads can be big, but only from people who are signed in. Otherwise anyone could fill the disk through the forms
// that are open to everyone, such as signing in.
public static class SignedOutLimit
{
    public const long MaxBytes = 64 * 1024;

    // Call this after UseAuthentication.
    public static IApplicationBuilder UseSignedOutLimit(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                return next(context);
            }

            // Cuts off a request that doesn't say its size first.
            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            {
                limit.MaxRequestBodySize = MaxBytes;
            }

            // Not again for the page that says so (ErrorPages.cs).
            if (context.Request.ContentLength > MaxBytes && context.Features.Get<IStatusCodeReExecuteFeature>() is null)
            {
                context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                return Task.CompletedTask;
            }

            return next(context);
        });
}
