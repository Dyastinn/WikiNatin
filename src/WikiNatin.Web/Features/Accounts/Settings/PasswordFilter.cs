using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// Runs before every page. Someone with a temporary password can only change it, or sign out.
public class PasswordFilter : IAsyncResourceFilter
{
    public Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var isAllowed = context.RouteData.Values["page"] is "/Accounts/Settings/Settings" or "/Accounts/SignOut/SignOut"
            or ErrorModel.PageName;
        if (!isAllowed && context.HttpContext.User.MustChangePassword())
        {
            context.Result = new RedirectToPageResult("/Accounts/Settings/Settings");
            return Task.CompletedTask;
        }

        return next();
    }
}
