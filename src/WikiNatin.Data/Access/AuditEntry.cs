namespace WikiNatin.Data;

// Something important that someone did. The names are kept as they were then, so it can still be read after a page or
// role is renamed or deleted.
public class AuditEntry
{
    public long Id { get; set; }
    public required DateTimeOffset At { get; set; }

    // Null for a command on the server.
    public long? ActorId { get; set; }
    public required string ActorName { get; set; }
    public required AuditAction Action { get; set; }

    // What it was done to, such as "Network › Wi-Fi".
    public required string Subject { get; set; }
    public required string Details { get; set; }
}
