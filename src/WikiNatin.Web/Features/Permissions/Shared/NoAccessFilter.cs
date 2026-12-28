using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Permissions;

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
                context.HttpContext.User.FindUserId(), context.RouteData.Values["page"], context.RouteData.Values["id"]);
        }

        context.Result = problem.CanView ? new ForbidResult() : new NotFoundResult();
    }
}
