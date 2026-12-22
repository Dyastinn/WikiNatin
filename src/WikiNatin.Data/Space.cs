namespace WikiNatin.Data;

public class Space
{
    public long Id { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public string? Description { get; set; }

    // Empty for spaces from before this was stored.
    public DateTimeOffset? CreatedAt { get; set; }

    // The user. Empty until people can sign in (D5).
    public long? CreatedById { get; set; }

    // Set when the space is deleted. Deleted rows are hidden, not removed.
    public DateTimeOffset? DeletedAt { get; set; }
}
