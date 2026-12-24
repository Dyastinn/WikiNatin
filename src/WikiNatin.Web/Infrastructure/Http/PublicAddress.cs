using System.Net;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.HttpOverrides;

namespace WikiNatin.Web.Infrastructure;

// The address people type in their browser, such as https://wiki.example.com (PUBLIC_ADDRESS in .env). The proxy in
// front of the app does the HTTPS, so the app itself only sees HTTP and has to be told.
public static class PublicAddress
{
    private const string Setting = "PublicAddress";
    private const string OneYear = "max-age=31536000";

    public static WebApplication UsePublicAddress(this WebApplication app)
    {
        var address = Read(app.Configuration);
        if (address is not null)
        {
            app.UseForwardedHeaders(ReadVisitor());

            // Always this address, whatever the request says, so nobody can make the app write links to another site.
            app.Use((context, next) =>
            {
                context.Request.Scheme = address.Scheme;
                context.Request.Host = HostString.FromUriComponent(address);
                context.Response.Headers.StrictTransportSecurity = OneYear;
                return next(context);
            });
        }
        else if (!app.Environment.IsDevelopment())
        {
            app.Logger.LogWarning("PUBLIC_ADDRESS is not set, so passwords and pages may travel without HTTPS. "
                + "That is only fine for trying it out on one computer.");
        }

        // For every cookie, also ones that are added later. Only with HTTPS can a cookie be limited to it.
        app.UseCookiePolicy(new CookiePolicyOptions
        {
            HttpOnly = HttpOnlyPolicy.Always,
            Secure = address is null ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always,
        });
        return app;
    }

    // The proxy also says who the visitor is, to count sign-in tries (AddressLimit.cs). Only the last address counts:
    // the proxy wrote that one, and anything before it can be made up. Only from this machine or its private network.
    private static ForwardedHeadersOptions ReadVisitor()
    {
        var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor, ForwardLimit = 1 };
        foreach (var network in (string[])["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fc00::/7"])
        {
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        }

        return options;
    }

    // Null when it is not set.
    public static Uri? Read(IConfiguration configuration)
    {
        var text = configuration[Setting];
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return Uri.TryCreate(text.Trim(), UriKind.Absolute, out var address)
            && address.Scheme == Uri.UriSchemeHttps && address.PathAndQuery == "/" && address.UserInfo == ""
            ? address
            : throw new InvalidOperationException(
                $"PUBLIC_ADDRESS must be like https://wiki.example.com, without anything after the name. It is \"{text}\".");
    }
}
