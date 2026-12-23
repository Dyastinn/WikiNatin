namespace WikiNatin.Data;

// Set by an Admin. One row for the whole wiki.
public class AuditSettings
{
    public const int OnlyId = 1;

    public int Id { get; set; } = OnlyId;

    // Older entries are deleted.
    public required int KeepYears { get; set; }
}
