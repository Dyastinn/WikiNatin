using WikiNatin.Data;
using WikiNatin.Web;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Spaces;
using WikiNatin.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.Services.AddRazorPages(options => options.RootDirectory = "/Features")
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(UiText)));
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddLocalization();
builder.Services.AddWikiData();
builder.Services.AddSpaces();
builder.Services.AddPages();
builder.Services.AddSingleton<MigrationState>();
builder.Services.AddScoped<DatabaseStatus>();
builder.Services.AddHostedService<MigrationWorker>();
builder.Services.AddHealthChecks().AddCheck<DatabaseStatus>("database");

var app = builder.Build();

app.UseSecurityHeaders();
app.UseStaticFiles();
app.MapHealthChecks("/health");
app.MapRazorPages();

app.Run();
