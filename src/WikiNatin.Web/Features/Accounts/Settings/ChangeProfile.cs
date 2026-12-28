using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;
using WikiNatin.Web.Features.Files;

namespace WikiNatin.Web.Features.Accounts;

// The name and picture others see, also on what the user wrote before. Without a new picture, they keep the one they
// have, unless it is removed.
public record ChangeProfileCommand(long UserId, string Name, NewPicture? Picture = null, bool RemovePicture = false);

public class ChangeProfileHandler(
    WikiDbContext db, StorePictureHandler storePicture, ILogger<ChangeProfileHandler> logger)
{
    // Sharp enough for Account settings, where it is shown largest, also on screens with twice the pixels.
    private const int PictureSide = 400;

    // Returns what is wrong with the picture. Then nothing is saved. Null when all is saved.
    public async Task<StoreFileStatus?> HandleAsync(ChangeProfileCommand command, CancellationToken cancellationToken)
    {
        var picture = command.Picture is null
            ? null
            : await storePicture.HandleAsync(
                new StorePictureCommand(command.Picture, command.UserId, PictureSide), cancellationToken);
        if (picture is not null and not { Status: StoreFileStatus.Stored })
        {
            return picture.Status;
        }

        var name = command.Name.Trim();
        var pictureId = picture?.FileId;
        var changesPicture = picture is not null || command.RemovePicture;
        await db.Users
            .Where(user => user.Id == command.UserId)
            .ExecuteUpdateAsync(
                user =>
                {
                    user.SetProperty(u => u.Name, name);
                    if (changesPicture)
                    {
                        user.SetProperty(u => u.PictureId, pictureId);
                    }
                },
                cancellationToken);
        logger.LogInformation("User {UserId} changed their name or picture.", command.UserId);
        return null;
    }
}
