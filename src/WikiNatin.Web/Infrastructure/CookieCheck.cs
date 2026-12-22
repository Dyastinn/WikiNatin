using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using WikiNatin.Data;

namespace WikiNatin.Web.Infrastructure;

// Reads the user and their roles again on every request, instead of trusting what was true at sign-in.
// So a new password or another role counts right away.
public static class CookieCheck
{
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var services = context.HttpContext.RequestServices;
        try
        {
            var signInManager = services.GetRequiredService<SignInManager<User>>();
            var user = await signInManager.ValidateSecurityStampAsync(context.Principal);
            if (user is null || user.DisabledAt is not null)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(context.Scheme.Name);
                return;
            }

            context.ReplacePrincipal(await signInManager.CreateUserPrincipalAsync(user));
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // Without a database nobody can be checked, so nobody is signed in. The cookie stays for later.
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(CookieCheck))
                .LogError(error, "Could not check who is signed in.");
            context.RejectPrincipal();
        }
    }
}
