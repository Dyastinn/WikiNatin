using Microsoft.EntityFrameworkCore;
using Npgsql;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Sections;
using WikiNatin.Web.Features.Tags;

namespace WikiNatin.Web.Features.Pages;

// RevisionNumber is the revision the person started from. 0 for a new page.
public record SaveDraftCommand(
    long UserId, DraftPlace Place, int RevisionNumber, string? Title, string? Html, IReadOnlyCollection<long> NewFileIds,
    IReadOnlyCollection<string?> TagNames);

public enum SaveDraftResult
{
    Saved,
    PlaceNotFound,
    ContentRefused,
}

public class SaveDraftHandler(
    WikiDbContext db,
    RequireAccessHandler requireAccess,
    CheckPlaceHandler checkPlace,
    FindNewFilesHandler findNewFiles,
    ReadTagNamesHandler readTagNames,
    PageContentReader contentReader)
{
    public async Task<SaveDraftResult> HandleAsync(SaveDraftCommand command, CancellationToken cancellationToken)
    {
        if (!await PlaceExistsAsync(command.Place, cancellationToken))
        {
            return SaveDraftResult.PlaceNotFound;
        }

        await requireAccess.HandleAsync(
            new RequireAccessQuery(command.UserId, command.Place.GetAccessPlace(), AccessLevel.Edit), cancellationToken);

        var content = contentReader.Read(command.Html ?? "");
        var tags = readTagNames.Handle(new ReadTagNamesQuery(command.TagNames));
        if (content is null || tags is null)
        {
            return SaveDraftResult.ContentRefused;
        }

        var files = await findNewFiles.HandleAsync(new FindNewFilesQuery(command.UserId, command.NewFileIds), cancellationToken);
        var draft = new PageDraft
        {
            UserId = command.UserId,
            PageId = command.Place.PageId,
            SpaceId = command.Place.SpaceId,
            SectionId = command.Place.SectionId,
            RevisionNumber = command.RevisionNumber,
            Title = command.Title?.Trim() ?? "",
            Html = content.Html,
            FileIds = [.. files.Select(file => file.Id)],
            TagNames = [.. tags],
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        if (await UpdateAsync(draft, command, cancellationToken))
        {
            return SaveDraftResult.Saved;
        }

        try
        {
            db.PageDrafts.Add(draft);
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (
            error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another tab made the draft in between.
            await UpdateAsync(draft, command, cancellationToken);
        }

        return SaveDraftResult.Saved;
    }

    // False when there is no draft yet. The revision number stays the oldest one. Otherwise, opening an old draft
    // and writing on would hide that someone else saved the page.
    private async Task<bool> UpdateAsync(
        PageDraft draft, SaveDraftCommand command, CancellationToken cancellationToken) =>
        await db.PageDrafts
            .Of(command.UserId, command.Place)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(old => old.Title, draft.Title)
                    .SetProperty(old => old.Html, draft.Html)
                    .SetProperty(old => old.FileIds, draft.FileIds)
                    .SetProperty(old => old.TagNames, draft.TagNames)
                    .SetProperty(old => old.UpdatedAt, draft.UpdatedAt),
                cancellationToken) > 0;

    private Task<bool> PlaceExistsAsync(DraftPlace place, CancellationToken cancellationToken) =>
        place.SpaceId is null
            ? db.Nodes.AnyAsync(node => node.Id == place.PageId && node.Kind == NodeKind.Page, cancellationToken)
            : checkPlace.HandleAsync(new CheckPlaceQuery(place.SpaceId.Value, place.SectionId), cancellationToken);
}
