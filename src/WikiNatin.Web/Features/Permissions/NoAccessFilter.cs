using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Permissions;

// An exception and not a result, so a page that forgets to look at the answer can't go on by accident.
public class NoAccessException(bool canView) : Exception("The user has no access to this.")
{
    public bool CanView { get; } = canView;
}

// Answers 403 when the user can view it but not do this, and otherwise 404, as if it doesn't exist.
public class NoAccessFilter(ILogger<NoAccessFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not NoAccessException problem)
        {
            return;
        }

        if (problem.CanView)
        {
            logger.LogWarning("User {UserId} was refused on {Page}, item {Id}.",
                context.HttpContext.User.GetUserId(), context.RouteData.Values["page"], context.RouteData.Values["id"]);
        }

        context.Result = problem.CanView ? new ForbidResult() : new NotFoundResult();
    }
}
