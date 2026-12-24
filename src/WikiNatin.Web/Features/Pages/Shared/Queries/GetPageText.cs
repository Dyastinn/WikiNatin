namespace WikiNatin.Web.Features.Pages;

public record GetPageTextQuery(long Id, long UserId);

public record PageText(string Title, string Html);

public class GetPageTextHandler(GetPageHandler getPage, PageContentReader reader)
{
    // The newest text without its images, to use it somewhere else. Null when the user can't view the page.
    public async Task<PageText?> HandleAsync(GetPageTextQuery query, CancellationToken cancellationToken)
    {
        var page = await getPage.HandleAsync(new GetPageQuery(query.Id, query.UserId), cancellationToken);
        return page is null
            ? null
            : new PageText(page.Title, PageContentReader.KeepImages(reader.Read(page.Html)!, new HashSet<long>()).Html);
    }
}
