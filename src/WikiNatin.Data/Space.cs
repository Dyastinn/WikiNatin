namespace WikiNatin.Data;

public class Space
{
    public long Id { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public string? Description { get; set; }

    // Set when the space is deleted. Deleted rows are hidden, not removed.
    public DateTimeOffset? DeletedAt { get; set; }
}
