using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Pages;

public record CreatePageCommand(long SpaceId, string Title, string? Html);

public enum CreatePageStatus
{
    Created,
    SpaceNotFound,
    ContentRefused,
}

public record CreatePageResult(CreatePageStatus Status, long PageId = 0);

public class CreatePageHandler(WikiDbContext db, PageContentReader contentReader)
{
    public async Task<CreatePageResult> HandleAsync(CreatePageCommand command, CancellationToken cancellationToken)
    {
        if (!await db.Spaces.AnyAsync(space => space.Id == command.SpaceId, cancellationToken))
        {
            return new CreatePageResult(CreatePageStatus.SpaceNotFound);
        }

        var content = contentReader.Read(command.Html ?? "");
        if (content is null)
        {
            return new CreatePageResult(CreatePageStatus.ContentRefused);
        }

        var title = command.Title.Trim();
        var node = new Node { SpaceId = command.SpaceId, Title = title };
        node.Revisions.Add(new PageRevision
        {
            Number = 1,
            Title = title,
            Html = content.Html,
            PlainText = content.PlainText,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        db.Nodes.Add(node);
        await db.SaveChangesAsync(cancellationToken);

        return new CreatePageResult(CreatePageStatus.Created, node.Id);
    }
}
