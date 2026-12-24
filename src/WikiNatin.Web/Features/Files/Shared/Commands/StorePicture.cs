namespace WikiNatin.Web.Features.Files;

// A picture someone chose for a space, or for themselves.
public record NewPicture(string FileName, Stream Content);

// MaxSide is how many pixels wide and high it can be. A bigger one is made smaller.
public record StorePictureCommand(NewPicture Picture, long UserId, int MaxSide);

// Until something is saved with the picture, only who uploaded it can open it. The daily clean-up deletes one that
// nothing has (DeleteUnusedFiles.cs). Whoever calls this checks the access.
public class StorePictureHandler(GetUploadLimitsHandler getLimits, StoreFileHandler storeFile)
{
    public async Task<StoreFileResult> HandleAsync(StorePictureCommand command, CancellationToken cancellationToken)
    {
        var limits = await getLimits.HandleAsync(cancellationToken);
        return await storeFile.HandleAsync(
            new StoreFileCommand(
                command.UserId, command.Picture.FileName, command.Picture.Content, limits, MaxSide: command.MaxSide),
            cancellationToken);
    }
}
