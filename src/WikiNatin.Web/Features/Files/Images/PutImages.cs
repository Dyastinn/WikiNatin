using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

// Page can be a new one that isn't in the database yet. FileIds come from FindUsableImagesHandler.
public record PutImagesCommand(Node Page, IReadOnlySet<long> FileIds, long UserId);

// Puts the images of a text on its page. They are saved together with the page, by whoever calls this.
// Images that are no longer in the text stay on the page, because its older versions still show them (D8).
public class PutImagesHandler(WikiDbContext db)
{
    public async Task HandleAsync(PutImagesCommand command, CancellationToken cancellationToken)
    {
        if (command.FileIds.Count == 0)
        {
            return;
        }

        var ids = command.FileIds;
        var there = await db.PageFiles
            .IgnoreQueryFilters()
            .Where(file => file.NodeId == command.Page.Id && ids.Contains(file.FileId))
            .ToListAsync(cancellationToken);

        // Was an attachment that someone deleted, and is now back as an image.
        foreach (var file in there.Where(file => file.DeletedAt is not null))
        {
            file.DeletedAt = null;
            file.IsInText = true;
        }

        db.PageFiles.AddRange(ids.Except(there.Select(file => file.FileId)).Select(id => new PageFile
        {
            Node = command.Page,
            FileId = id,
            IsInText = true,
            AddedAt = DateTimeOffset.UtcNow,
            AddedById = command.UserId,
        }));
    }
}
