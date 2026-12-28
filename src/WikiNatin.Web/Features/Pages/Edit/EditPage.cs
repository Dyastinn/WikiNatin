using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Tags;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Pages;

// RevisionNumber is the revision the person started editing from. UserId is that person.
// NewFileIds are attachments to add, and RemovedFileIds the ones to take off the page.
// TagNames are all the tags it will have. Null leaves them as they are, as when an old version is restored.
public record EditPageCommand(
    long Id, int RevisionNumber, string Title, string? Html, long UserId,
    IReadOnlyCollection<long>? NewFileIds = null, IReadOnlyCollection<long>? RemovedFileIds = null,
    IReadOnlyCollection<string?>? TagNames = null);

public enum EditPageResult
{
    Saved,
    PageNotFound,
    ContentRefused,
    TooManyFiles,
    TagsRefused,

    // Someone else saved the page in the meantime. Nothing was changed.
    Conflict,
}

public class EditPageHandler(
    WikiDbContext db,
    RequireAccessHandler requireAccess,
    ReadContentHandler readContent,
    PutFilesHandler putFiles,
    RemoveFilesHandler removeFiles,
    ReadTagNamesHandler readTagNames,
    PutTagsHandler putTags)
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

        var tags = command.TagNames is null ? null : readTagNames.Handle(new ReadTagNamesQuery(command.TagNames));
        if (tags is null && command.TagNames is not null)
        {
            return EditPageResult.TagsRefused;
        }

        return await SaveAsync(node, newest + 1, content, tags, command, cancellationToken);
    }

    // Everything is saved, or nothing. Without tags, the page keeps the ones it has.
    private async Task<EditPageResult> SaveAsync(
        Node node, int number, PageContent content, IReadOnlyList<string>? tags, EditPageCommand command,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (command.RemovedFileIds is { Count: > 0 } removed)
        {
            await removeFiles.HandleAsync(new RemoveFilesCommand(command.Id, removed, command.UserId), cancellationToken);
        }

        if (!await putFiles.HandleAsync(
            new PutFilesCommand(node, content.ImageIds, command.NewFileIds ?? [], command.UserId), cancellationToken))
        {
            return EditPageResult.TooManyFiles;
        }

        node.Title = command.Title.Trim();
        node.Revisions.Add(new PageRevision
        {
            Number = number,
            Title = node.Title,
            Html = content.Html,
            PlainText = content.PlainText,
            CreatedAt = DateTimeOffset.UtcNow,
            AuthorId = command.UserId,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (tags is not null)
            {
                await putTags.HandleAsync(new PutTagsCommand(command.Id, tags, command.UserId), cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return EditPageResult.Saved;
        }
        catch (DbUpdateException error) when (error.IsDuplicate())
        {
            // Someone saved this revision number between the check and the save.
            return EditPageResult.Conflict;
        }
    }
}
