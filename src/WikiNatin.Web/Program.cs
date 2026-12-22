using Microsoft.Extensions.Localization;
using WikiNatin.Data;
using WikiNatin.Web.Features.Accounts;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Roles;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Spaces;
using WikiNatin.Web.Features.Users;
using WikiNatin.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.Services.AddRazorPages(options =>
    {
        options.RootDirectory = "/Features";
        options.Conventions.AuthorizeFolder("/Users", IdentityServices.ManageUsers);
        options.Conventions.AuthorizeFolder("/Roles", IdentityServices.ManageUsers);
        options.Conventions.AuthorizeFolder("/Spaces/Create", IdentityServices.CreateSpaces);
    })
    .AddMvcOptions(options =>
    {
        options.Filters.AddService<SetupFilter>();
        options.Filters.AddService<PasswordFilter>();
        options.Filters.AddService<NoAccessFilter>();
    })
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (_, factory) => new FeatureText(factory));
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddLocalization();
builder.Services.AddSingleton<IStringLocalizer, FeatureText>();
builder.Services.AddWikiData();
builder.Services.AddWikiIdentity();
builder.Services.AddAccounts();
builder.Services.AddUsers();
builder.Services.AddRoles();
builder.Services.AddPermissions();
builder.Services.AddSpaces();
builder.Services.AddSections();
builder.Services.AddPages();
builder.Services.AddSingleton<MigrationState>();
builder.Services.AddScoped<DatabaseStatus>();
builder.Services.AddHostedService<MigrationWorker>();
builder.Services.AddHealthChecks().AddCheck<DatabaseStatus>("database");

var app = builder.Build();

if (ServerCommands.IsCommand(args))
{
    return await ServerCommands.RunAsync(app.Services, args, Console.Out);
}

app.UseSecurityHeaders();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapRazorPages();

app.Run();
return 0;
