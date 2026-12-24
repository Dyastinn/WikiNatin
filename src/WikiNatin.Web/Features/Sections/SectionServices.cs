namespace WikiNatin.Web.Features.Sections;

public static class SectionServices
{
    public static IServiceCollection AddSections(this IServiceCollection services) => services
        .AddScoped<CheckPlaceHandler>()
        .AddScoped<HoldPlaceHandler>()
        .AddScoped<CreateSectionHandler>()
        .AddScoped<RenameSectionHandler>()
        .AddScoped<ReorderItemHandler>()
        .AddScoped<GetItemHandler>()
        .AddScoped<ListPlacesHandler>()
        .AddScoped<ListSpaceChoicesHandler>()
        .AddScoped<GetPlaceChoiceHandler>()
        .AddScoped<ListMoveChangesHandler>()
        .AddScoped<MoveItemHandler>()
        .AddScoped<CopyItemHandler>()
        .AddScoped<CountInsideHandler>()
        .AddScoped<ListInsideHandler>()
        .AddScoped<DeleteSectionHandler>()
        .AddScoped<GetSectionHandler>()
        .AddScoped<GetPathHandler>()
        .AddScoped<ListChildrenHandler>()
        .AddScoped<ListAboveHandler>()
        .AddScoped<ListSharedHandler>()
        .AddScoped<GetTreeHandler>();
}
