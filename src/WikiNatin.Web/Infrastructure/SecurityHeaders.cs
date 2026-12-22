namespace WikiNatin.Web.Infrastructure;

public static class SecurityHeaders
{
    // Browsers may load only our own files, and other sites can't show ours in a frame.
    private const string ContentSecurityPolicy =
        "default-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    // Call this before anything that sends a response, so every response is covered.
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            context.Response.Headers.ContentSecurityPolicy = ContentSecurityPolicy;
            return next(context);
        });
}
