using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

// Page can be a new one that isn't in the database yet. ImageIds come from FindUsableImagesHandler. NewFileIds are the
// attachments the person added.
public record PutFilesCommand(Node Page, IReadOnlySet<long> ImageIds, IReadOnlyCollection<long> NewFileIds, long UserId);

// Puts the images of a text on its page, and new attachments. They are saved together with the page,
// by whoever calls this. Images that are no longer in the text stay on the page, because its older versions still show
// them (D8). Attachments stay until someone removes them.
public class PutFilesHandler(WikiDbContext db, GetUploadLimitsHandler getLimits, FindNewFilesHandler findNewFiles)
{
    // False when the page would have too many attachments.
    public async Task<bool> HandleAsync(PutFilesCommand command, CancellationToken cancellationToken)
    {
        var newFiles = await findNewFiles.HandleAsync(new FindNewFilesQuery(command.UserId, command.NewFileIds), cancellationToken);
        var attached = newFiles.Select(file => file.Id).Except(command.ImageIds).ToList();
        if (attached.Count > 0)
        {
            var limits = await getLimits.HandleAsync(cancellationToken);
            var count = await db.PageFiles.CountAsync(file => file.NodeId == command.Page.Id && !file.IsInText, cancellationToken);
            if (count + attached.Count > limits.MaxFiles)
            {
                return false;
            }

            Add(command, attached, isInText: false);
        }

        if (command.ImageIds.Count == 0)
        {
            return true;
        }

        var ids = command.ImageIds;
        var there = await db.PageFiles
            .IgnoreQueryFilters()
            .Where(file => file.NodeId == command.Page.Id && ids.Contains(file.FileId))
            .ToListAsync(cancellationToken);

        // Was an attachment that someone removed, and is now back as an image.
        foreach (var file in there.Where(file => file.DeletedAt is not null))
        {
            file.DeletedAt = null;
            file.IsInText = true;
        }

        Add(command, ids.Except(there.Select(file => file.FileId)), isInText: true);
        return true;
    }

    private void Add(PutFilesCommand command, IEnumerable<long> ids, bool isInText) =>
        db.PageFiles.AddRange(ids.Select(id => new PageFile
        {
            Node = command.Page,
            FileId = id,
            IsInText = isInText,
            AddedAt = DateTimeOffset.UtcNow,
            AddedById = command.UserId,
        }));
}
