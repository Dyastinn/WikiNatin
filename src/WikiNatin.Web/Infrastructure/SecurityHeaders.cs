namespace WikiNatin.Web.Infrastructure;

public static class SecurityHeaders
{
    // Browsers may load only our own files, and other sites can't show ours in a frame.
    private const string ContentSecurityPolicy =
        "default-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    // Call this before anything that sends a response, so every response is covered. Only the page for errors is
    // before it (ErrorPages.cs).
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = ContentSecurityPolicy;

            // Browsers must trust the file type we send, not guess it.
            headers.XContentTypeOptions = "nosniff";

            // Other sites don't learn which page a reader came from.
            headers["Referrer-Policy"] = "same-origin";
            return next(context);
        });
}
