namespace WikiNatin.Web.Infrastructure;

public static class SecurityHeaders
{
    // Browsers may load only our own files, and other sites can't show ours in a frame.
    private const string ContentSecurityPolicy =
        "default-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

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

            // Other sites can't load our images, or keep a hold on a window that shows a page of ours.
            headers["Cross-Origin-Resource-Policy"] = "same-origin";
            headers["Cross-Origin-Opener-Policy"] = "same-origin";

            // Search engines and AI crawlers may not keep or show anything, also when a link to us is somewhere else.
            // This and robots.txt only ask. What keeps them out is that every page needs signing in.
            headers["X-Robots-Tag"] = "noindex, nofollow, noarchive, nosnippet";

            // We use none of these, so nothing in a page can ask for them either.
            headers["Permissions-Policy"] = "camera=(), geolocation=(), microphone=()";
            return next(context);
        });
}
