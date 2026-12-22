using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Spaces;

namespace WikiNatin.IntegrationTests;

// Creates content the way the app does, without going through the forms.
public static class TestContent
{
    public static async Task<long> CreateSpaceAsync(this TestApp app, string name)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CreateSpaceHandler>()
            .HandleAsync(new CreateSpaceCommand(name, null, null), CancellationToken.None);
    }

    public static async Task<long> CreateSectionAsync(this TestApp app, long space, string name, long? parent = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<CreateSectionHandler>()
            .HandleAsync(new CreateSectionCommand(space, parent, name, null), CancellationToken.None))!.Value;
    }

    public static async Task<long> CreatePageAsync(this TestApp app, long space, string title, long? section = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<CreatePageHandler>()
            .HandleAsync(new CreatePageCommand(space, title, "<p>Hi</p>", null, section), CancellationToken.None)).PageId;
    }
}
