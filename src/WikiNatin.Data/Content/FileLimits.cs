namespace WikiNatin.Data;

// What people can upload, set by an Admin. One row for the whole wiki.
public class FileLimits
{
    public const int OnlyId = 1;

    public int Id { get; set; } = OnlyId;
    public required int MaxMegabytes { get; set; }

    // On one page.
    public required int MaxFiles { get; set; }

    // The allowed endings of names, with a space between them.
    public required string Types { get; set; }
}
