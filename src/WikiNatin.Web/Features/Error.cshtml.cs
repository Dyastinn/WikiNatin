using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features;

// The names of the texts in ErrorText.resx.
public enum ErrorKind
{
    NotFound,
    NotAllowed,
    NotAccepted,
    Failed,
}

// Shown in place of an answer without content, such as a 404, and when something fails (ErrorPages.cs).
// The address and the status code stay those of the request. It must work without a database, and for a form too.
[AllowAnonymous]
[IgnoreAntiforgeryToken]
public class ErrorModel(ILogger<ErrorModel> logger) : PageModel
{
    public const string PageName = "/Error";

    public ErrorKind Kind { get; private set; }

    // Also in the log, so whoever runs the server can find what went wrong. Only when something failed.
    public string? Reference { get; private set; }

    // Not OnGet, because a form or an upload can fail too.
    public override void OnPageHandlerExecuting(PageHandlerExecutingContext context)
    {
        if (Response.StatusCode == StatusCodes.Status200OK)
        {
            Response.StatusCode = StatusCodes.Status404NotFound; // Someone typed /error themselves.
        }

        Kind = Response.StatusCode switch
        {
            StatusCodes.Status404NotFound => ErrorKind.NotFound,
            StatusCodes.Status403Forbidden => ErrorKind.NotAllowed,
            < StatusCodes.Status500InternalServerError => ErrorKind.NotAccepted,
            _ => ErrorKind.Failed,
        };

        if (HttpContext.Features.Get<IExceptionHandlerFeature>() is { } failed)
        {
            // The error itself is in the line before this one. No address, because people can put anything in it.
            Reference = HttpContext.TraceIdentifier;
            logger.LogError("Error {Reference}: {Error} on {Page}, item {Id}, for user {UserId}.",
                Reference, failed.Error.GetType().Name, failed.RouteValues?["page"], failed.RouteValues?["id"], User.FindUserId());
        }
    }
}
