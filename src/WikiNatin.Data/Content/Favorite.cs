namespace WikiNatin.Data;

// A section or page someone marked, to find it again on their home page. Only they see it.
public class Favorite
{
    public long UserId { get; set; }
    public long NodeId { get; set; }
    public Node Node { get; set; } = null!;
    public required DateTimeOffset AddedAt { get; set; }
}
