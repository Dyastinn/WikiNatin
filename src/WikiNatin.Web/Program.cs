var builder = WebApplication.CreateBuilder(args);

// Turn on Razor Pages and look for them under Features/.
builder.Services.AddRazorPages(options => options.RootDirectory = "/Features");

var app = builder.Build();

app.UseStaticFiles();   // serve wwwroot/
app.MapRazorPages();    // give each page its address

app.Run();