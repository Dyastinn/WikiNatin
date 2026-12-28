namespace WikiNatin.Data;

// A section or a page. Both are in one table because they share one tree.
public class Node
{
    public long Id { get; set; }
    public long SpaceId { get; set; }
    public Space Space { get; set; } = null!;

    // The section it is in. Null at the top level of the space.
    public long? ParentId { get; set; }
    public Node? Parent { get; set; }

    public NodeKind Kind { get; set; }

    // The name of a section. For a page, the title of its newest revision, so lists don't have to read those.
    public required string Title { get; set; }

    // The order among what is in the same space or section. Lower comes first. Numbers can be missing.
    public int Position { get; set; }

    // Access from above stops here: only grants on this item, or on something inside it, count (D15).
    public bool IsPrivate { get; set; }

    // Empty for sections from before this was stored.
    public DateTimeOffset? CreatedAt { get; set; }

    // The user who made it. Empty for content from before accounts.
    public long? CreatedById { get; set; }
    public User? CreatedBy { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    // Only pages have these.
    public List<PageRevision> Revisions { get; } = [];
}
