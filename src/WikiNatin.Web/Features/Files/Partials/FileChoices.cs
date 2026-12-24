namespace WikiNatin.Web.Features.Files;

// What _FileChoices.cshtml needs: the attachments of a page, which of them were ticked to be removed, and the files that
// saving will attach.
public record FileChoices(IReadOnlyList<FileSummary> Files, IReadOnlyCollection<long> RemovedIds, IReadOnlyList<NewFile> NewFiles);
