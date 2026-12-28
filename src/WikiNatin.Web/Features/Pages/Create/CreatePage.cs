using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Tags;

namespace WikiNatin.Web.Features.Pages;

// Without a section, the page is at the top level of the space. Without BelowId, it goes to the end.
// UserId is who writes it. NewFileIds are the attachments, and TagNames the tags.
public record CreatePageCommand(
    long SpaceId, string Title, string? Html, long UserId, long? SectionId = null, long? BelowId = null,
    IReadOnlyCollection<long>? NewFileIds = null, IReadOnlyCollection<string?>? TagNames = null);

public enum CreatePageStatus
{
    Created,
    PlaceNotFound,
    ContentRefused,
    TooManyFiles,
    TagsRefused,
}

public record CreatePageResult(CreatePageStatus Status, long PageId = 0);

public class CreatePageHandler(
    WikiDbContext db,
    RequireAccessHandler requireAccess,
    HoldPlaceHandler holdPlace,
    ReadContentHandler readContent,
    PutFilesHandler putFiles,
    ReadTagNamesHandler readTagNames,
    PutTagsHandler putTags)
{
    public async Task<CreatePageResult> HandleAsync(CreatePageCommand command, CancellationToken cancellationToken)
    {
        var content = await readContent.HandleAsync(new ReadContentQuery(command.Html, command.UserId), cancellationToken);
        if (content is null)
        {
            return new CreatePageResult(CreatePageStatus.ContentRefused);
        }

        var tags = readTagNames.Handle(new ReadTagNamesQuery(command.TagNames ?? []));
        if (tags is null)
        {
            return new CreatePageResult(CreatePageStatus.TagsRefused);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var position = await holdPlace.HandleAsync(
            new HoldPlaceCommand(command.SpaceId, command.SectionId, command.BelowId), cancellationToken);
        if (position is null)
        {
            return new CreatePageResult(CreatePageStatus.PlaceNotFound);
        }

        await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNew(command.SpaceId, command.SectionId), AccessLevel.Edit), cancellationToken);

        var node = CreateNode(command, position.Value, content);
        db.Nodes.Add(node);
        if (!await putFiles.HandleAsync(
            new PutFilesCommand(node, content.ImageIds, command.NewFileIds ?? [], command.UserId), cancellationToken))
        {
            return new CreatePageResult(CreatePageStatus.TooManyFiles);
        }

        await db.SaveChangesAsync(cancellationToken);
        await putTags.HandleAsync(new PutTagsCommand(node.Id, tags, command.UserId), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new CreatePageResult(CreatePageStatus.Created, node.Id);
    }

    // The page with its first version.
    private static Node CreateNode(CreatePageCommand command, int position, PageContent content)
    {
        var title = command.Title.Trim();
        var now = DateTimeOffset.UtcNow;
        var node = new Node
        {
            SpaceId = command.SpaceId,
            ParentId = command.SectionId,
            Kind = NodeKind.Page,
            Title = title,
            Position = position,
            CreatedAt = now,
            CreatedById = command.UserId,
        };
        node.Revisions.Add(new PageRevision
        {
            Number = 1,
            Title = title,
            Html = content.Html,
            PlainText = content.PlainText,
            CreatedAt = now,
            AuthorId = command.UserId,
        });
        return node;
    }
}
