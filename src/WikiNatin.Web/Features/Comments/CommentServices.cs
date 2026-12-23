namespace WikiNatin.Web.Features.Comments;

public static class CommentServices
{
    public static IServiceCollection AddComments(this IServiceCollection services) => services
        .AddScoped<ListCommentsHandler>()
        .AddScoped<AddCommentHandler>()
        .AddScoped<GetCommentHandler>()
        .AddScoped<DeleteCommentHandler>();
}
