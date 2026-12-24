namespace WikiNatin.Data;

// A section or page an Admin put on the home page of everyone who can view it.
public class PinnedItem
{
    public long NodeId { get; set; }
    public Node Node { get; set; } = null!;
    public required DateTimeOffset PinnedAt { get; set; }
}
