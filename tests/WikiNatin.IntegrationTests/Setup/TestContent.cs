using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WikiNatin.Data;
using WikiNatin.Web.Features.Pages;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Spaces;

namespace WikiNatin.IntegrationTests;

// Creates content the way the app does, without going through the forms.
public static class TestContent
{
    // Like a space from before accounts: nobody made it, and no role has access.
    public static async Task<long> CreateSpaceAsync(this TestApp app, string name, string? description = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var space = new Space { Name = name, Slug = "", Description = description, CreatedAt = DateTimeOffset.UtcNow };
        scope.ServiceProvider.GetRequiredService<WikiDbContext>().Spaces.Add(space);
        await scope.ServiceProvider.GetRequiredService<SpaceSlugSaver>().SaveAsync(space, CancellationToken.None);
        return space.Id;
    }

    public static async Task<long> CreateSectionAsync(this TestApp app, long space, string name, long? parent = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<CreateSectionHandler>()
            .HandleAsync(new CreateSectionCommand(space, parent, name, app.AdminId), CancellationToken.None))!.Value;
    }

    public static async Task<long> CreatePageAsync(this TestApp app, long space, string title, long? section = null)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<CreatePageHandler>()
            .HandleAsync(new CreatePageCommand(space, title, "<p>Hi</p>", app.AdminId, section), CancellationToken.None)).PageId;
    }

    // Makes what is there now look like it is from before accounts.
    public static async Task ForgetAuthorsAsync(this TestApp app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<WikiDbContext>().PageRevisions
            .ExecuteUpdateAsync(set => set.SetProperty(revision => revision.AuthorId, (long?)null));
    }

    // Like choosing a level on the Access page. None takes the role away.
    public static async Task GiveAsync(this TestApp app, long role, AccessPlace place, AccessLevel level)
    {
        var before = level == AccessLevel.None ? AccessLevel.View : AccessLevel.None; // Only a change is saved.
        await using var scope = app.Services.CreateAsyncScope();
        Assert.Equal(ChangeAccessResult.Saved, await scope.ServiceProvider.GetRequiredService<SetGrantsHandler>().HandleAsync(
            new SetGrantsCommand(app.AdminId, place, [new LevelChoice { Id = role, Level = level, Before = before }]),
            CancellationToken.None));
    }
}
