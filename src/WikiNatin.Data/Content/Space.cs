namespace WikiNatin.Data;

public class Space
{
    public long Id { get; set; }
    public required string Name { get; set; }
    public required string Slug { get; set; }
    public string? Description { get; set; }

    // Shown on its card instead of a color. An image that is only used here.
    public long? PictureId { get; set; }
    public StoredFile? Picture { get; set; }

    // Empty for spaces from before this was stored.
    public DateTimeOffset? CreatedAt { get; set; }

    // The user who made it. Empty for content from before accounts.
    public long? CreatedById { get; set; }
    public User? CreatedBy { get; set; }

    // Set when the space is deleted. Deleted rows are hidden, not removed.
    public DateTimeOffset? DeletedAt { get; set; }
}
