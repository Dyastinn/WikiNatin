using WikiNatin.Web.Features.Files;

namespace WikiNatin.Web.Features.Spaces;

// Id is null when nothing was saved. That is because of the picture, or else because the space is gone or the user
// can't create one.
public record SaveSpaceResult(long? Id, StoreFileStatus? PictureProblem = null);
