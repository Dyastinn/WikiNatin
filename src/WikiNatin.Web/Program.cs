using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using WikiNatin.Data;
using WikiNatin.Web.Features.Accounts;
using WikiNatin.Web.Features.Audit;
using WikiNatin.Web.Features.Comments;
using WikiNatin.Web.Features.Export;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Navigation;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.RecycleBin;
using WikiNatin.Web.Features.Roles;
using WikiNatin.Web.Features.Search;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Shortcuts;
using WikiNatin.Web.Features.Spaces;
using WikiNatin.Web.Features.Tags;
using WikiNatin.Web.Features.Templates;
using WikiNatin.Web.Features.Users;
using WikiNatin.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddSettingsFile();
// Only does something when Windows started it as a service (docs/install-on-windows.md).
builder.Services.AddWindowsService(options => options.ServiceName = "WikiNatin");

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.Services.AddRazorPages(options =>
    {
        options.RootDirectory = "/Features";
        options.Conventions.AuthorizeFolder("/Users", IdentityServices.ManageUsers);
        options.Conventions.AuthorizeFolder("/Roles", IdentityServices.ManageUsers);
        options.Conventions.AuthorizeFolder("/About", IdentityServices.ManageUsers);
        options.Conventions.AuthorizeFolder("/Files/Limits", IdentityServices.AdminOnly);
        options.Conventions.AuthorizeFolder("/Search/Variants", IdentityServices.AdminOnly);
        options.Conventions.AuthorizeFolder("/Search/Record", IdentityServices.AdminOnly);
        options.Conventions.AuthorizeFolder("/Templates", IdentityServices.AdminOnly);
        options.Conventions.AuthorizeFolder("/Audit", IdentityServices.AdminOnly);
        options.Conventions.AuthorizeFolder("/RecycleBin", IdentityServices.AdminOnly);
        options.Conventions.AuthorizeFolder("/Shortcuts/Pin", IdentityServices.AdminOnly);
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
// Such as letters in a field for a number.
builder.Services.AddOptions<MvcOptions>().Configure<IStringLocalizer>((options, text) =>
    options.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor((_, _) => text["App.ValueNotValid"]));
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddLocalization();
builder.Services.AddSingleton<IStringLocalizer, FeatureText>();
builder.Services.AddWikiData();
builder.Services.AddWikiIdentity();
builder.Services.AddCompanyLogin(builder.Configuration);
builder.Services.AddWindowsLogin(builder.Configuration);
builder.Services.AddSingleton<IValidateOptions<MailSettings>, MailSettingsCheck>();
builder.Services.AddOptions<MailSettings>().BindConfiguration("Mail").ValidateOnStart();
builder.Services.AddSingleton<MailSender>();
builder.Services.AddAccounts();
builder.Services.AddUsers();
builder.Services.AddRoles();
builder.Services.AddPermissions();
builder.Services.AddSpaces();
builder.Services.AddNavigation();
builder.Services.AddSections();
builder.Services.AddPages();
builder.Services.AddFiles();
builder.Services.AddSearch();
builder.Services.AddShortcuts();
builder.Services.AddTemplates();
builder.Services.AddTags();
builder.Services.AddComments();
builder.Services.AddExport();
builder.Services.AddAudit();
builder.Services.AddRecycleBin();
builder.Services.AddUpdateCheck(builder.Configuration);
builder.Services.AddSingleton<MigrationState>();
builder.Services.AddScoped<DatabaseStatus>();
builder.Services.AddHostedService<MigrationWorker>();
builder.Services.AddHealthChecks().AddCheck<DatabaseStatus>("database");

var app = builder.Build();

if (ServerCommands.IsCommand(args))
{
    return await ServerCommands.RunAsync(app.Services, args, Console.Out);
}

app.UseFailedPage();
app.UseSecurityHeaders();
app.UsePublicAddress();
app.UseUploadLimit();
app.UseStatusPages();
app.UseStaticFiles(new StaticFileOptions
{
    // The browser keeps them, but asks each time whether they changed. Otherwise, after an update it could use a new page
    // with an old script.
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache",
});
app.UseOnlyOwnSignIn();
app.UseAuthentication();
app.UseSignedOutLimit();
app.UseAuthorization();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapRazorPages();

app.Run();
return 0;
