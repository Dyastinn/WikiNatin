namespace WikiNatin.Web.Features.Files;

// What _PictureField.cshtml needs. PictureId is the picture there is now. Form is the name of the form on the page,
// with the fields Picture and RemovePicture. The picture of a person is round.
public record PictureField(UploadLimits Limits, long? PictureId = null, string Form = "Form", bool IsPerson = false)
{
    // An Admin can leave out some of these, or all.
    public IReadOnlyList<string> Types => [.. Limits.Types.Where(FileType.IsImage)];
}
