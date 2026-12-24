namespace WikiNatin.Data;

// Set by an Admin. One row for the whole wiki.
public class RecycleBinSettings
{
    public const int OnlyId = 1;

    public int Id { get; set; } = OnlyId;

    // What was deleted longer ago is deleted for good.
    public required int KeepDays { get; set; }
}
