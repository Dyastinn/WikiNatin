namespace WikiNatin.Data;

// An uploaded file. Its content is on disk, not in the database. PageFile says which pages have it.
public class StoredFile
{
    public long Id { get; set; }

    // The name people see. Never used as a path.
    public required string Name { get; set; }

    // A random name for the file on disk.
    public required string StorageKey { get; set; }

    // Chosen by us from the kind of file, never by the browser that sent it.
    public required string ContentType { get; set; }

    public required long Size { get; set; }
    public required DateTimeOffset CreatedAt { get; set; }
    public long CreatedById { get; set; }
}
