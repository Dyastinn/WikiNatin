using Microsoft.EntityFrameworkCore;
using Npgsql;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Pages;

// RevisionNumber is the revision the person started editing from. UserId is that person.
public record EditPageCommand(long Id, int RevisionNumber, string Title, string? Html, long UserId);

public enum EditPageResult
{
    Saved,
    PageNotFound,
    ContentRefused,

    // Someone else saved the page in the meantime. Nothing was changed.
    Conflict,
}

public class EditPageHandler(
    WikiDbContext db, RequireAccessHandler requireAccess, ReadContentHandler readContent, PutImagesHandler putImages)
{
    public async Task<EditPageResult> HandleAsync(EditPageCommand command, CancellationToken cancellationToken)
    {
        await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, AccessPlace.ForNode(command.Id), AccessLevel.Edit), cancellationToken);
        var node = await db.Nodes.SingleOrDefaultAsync(
            node => node.Id == command.Id && node.Kind == NodeKind.Page, cancellationToken);
        if (node is null)
        {
            return EditPageResult.PageNotFound;
        }

        var newest = await db.PageRevisions
            .Where(revision => revision.NodeId == command.Id)
            .MaxAsync(revision => revision.Number, cancellationToken);
        if (newest != command.RevisionNumber)
        {
            return EditPageResult.Conflict;
        }

        var content = await readContent.HandleAsync(new ReadContentQuery(command.Html, command.UserId), cancellationToken);
        if (content is null)
        {
            return EditPageResult.ContentRefused;
        }

        await putImages.HandleAsync(new PutImagesCommand(node, content.ImageIds, command.UserId), cancellationToken);
        node.Title = command.Title.Trim();
        node.Revisions.Add(new PageRevision
        {
            Number = newest + 1,
            Title = node.Title,
            Html = content.Html,
            PlainText = content.PlainText,
            CreatedAt = DateTimeOffset.UtcNow,
            AuthorId = command.UserId,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return EditPageResult.Saved;
        }
        catch (DbUpdateException error) when (
            error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Someone saved this revision number between the check and the save.
            return EditPageResult.Conflict;
        }
    }
}
