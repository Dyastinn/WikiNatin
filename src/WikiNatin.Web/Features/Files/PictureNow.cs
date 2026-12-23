namespace WikiNatin.Web.Features.Files;

// What _PictureNow.cshtml needs. Id is the file, and Field is the name of the field that removes it. The picture of a
// person is round.
public record PictureNow(long Id, string Field, bool IsPerson = false);
