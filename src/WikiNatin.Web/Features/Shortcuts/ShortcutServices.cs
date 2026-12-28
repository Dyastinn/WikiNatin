namespace WikiNatin.Web.Features.Shortcuts;

public static class ShortcutServices
{
    public static IServiceCollection AddShortcuts(this IServiceCollection services) => services
        .AddScoped<IsFavoriteHandler>()
        .AddScoped<SetFavoriteHandler>()
        .AddScoped<ListFavoritesHandler>()
        .AddScoped<RecordViewHandler>()
        .AddScoped<ListRecentHandler>()
        .AddScoped<IsPinnedHandler>()
        .AddScoped<SetPinHandler>()
        .AddScoped<ListPinnedHandler>();
}
