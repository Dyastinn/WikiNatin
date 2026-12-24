namespace WikiNatin.Web.Features.Files;

// The key comes from ListStoredFilesHandler, which checks the access.
public record OpenStoredFileQuery(string StorageKey);

public class OpenStoredFileHandler(FileStore store)
{
    // Null when it isn't on disk.
    public Stream? Handle(OpenStoredFileQuery query) => store.Open(query.StorageKey);
}
