using WikiNatin.Web.Features.Files;

namespace WikiNatin.Web.Features.Pages;

// UserId is who saves the page.
public record ReadContentQuery(string? Html, long UserId);

// The text of a page that is about to be saved. An image the person can't open is left out. Otherwise, someone could
// write the address of a hidden image in a page, and wait until a person who can open it saves that page.
public class ReadContentHandler(PageContentReader reader, FindUsableImagesHandler findImages)
{
    // Null when the HTML is nested too deeply to be a real page.
    public async Task<PageContent?> HandleAsync(ReadContentQuery query, CancellationToken cancellationToken)
    {
        var content = reader.Read(query.Html ?? "");
        return content is null
            ? null
            : PageContentReader.KeepImages(
                content, await findImages.HandleAsync(new FindUsableImagesQuery(query.UserId, content.ImageIds), cancellationToken));
    }
}
