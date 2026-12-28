using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// Until the first account exists, every page leads to setup. After that, setup is gone. Runs before every page, except the
// one for errors, which would otherwise lead back to a failing page.
public class SetupFilter(DatabaseStatus database, SetupState state, IsSetUpHandler isSetUp) : IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        if (context.RouteData.Values["page"] is ErrorModel.PageName)
        {
            await next();
            return;
        }

        var isSetupPage = context.RouteData.Values["page"] is "/Accounts/Setup/Setup";
        var cancellationToken = context.HttpContext.RequestAborted;

        // Without a database nobody knows whether there is an account. The home page says what is wrong.
        if (!state.IsDone && !await database.IsReadyAsync(cancellationToken))
        {
            if (isSetupPage)
            {
                context.Result = new RedirectToPageResult("/Index");
                return;
            }

            await next();
            return;
        }

        var isDone = await isSetUp.HandleAsync(cancellationToken);
        if (isSetupPage && isDone)
        {
            context.Result = new NotFoundResult();
        }
        else if (!isSetupPage && !isDone)
        {
            context.Result = new RedirectToPageResult("/Accounts/Setup/Setup");
        }
        else
        {
            await next();
        }
    }
}
