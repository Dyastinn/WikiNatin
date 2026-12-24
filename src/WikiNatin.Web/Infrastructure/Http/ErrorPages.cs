namespace WikiNatin.Web.Infrastructure;

// Shows Features/Error.cshtml instead of an empty answer or a technical one.
public static class ErrorPages
{
    private const string Address = "/error";

    // Call this first: an error clears the headers, and what comes after this adds them again.
    // In Development, .NET shows the details of an error instead.
    public static WebApplication UseFailedPage(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler(Address);
        }

        return app;
    }

    // For answers that say no, such as 404 and 403. Those with content of their own stay as they are.
    public static WebApplication UseStatusPages(this WebApplication app)
    {
        app.UseStatusCodePagesWithReExecute(Address);
        return app;
    }
}
