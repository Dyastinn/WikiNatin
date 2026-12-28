namespace WikiNatin.Data;

// The last time someone opened a page, for "Recently viewed". Only they see it, and only the newest are kept.
public class PageView
{
    public long UserId { get; set; }
    public long NodeId { get; set; }
    public Node Node { get; set; } = null!;
    public required DateTimeOffset ViewedAt { get; set; }
}
