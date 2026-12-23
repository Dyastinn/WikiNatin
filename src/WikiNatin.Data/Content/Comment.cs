namespace WikiNatin.Data;

// What someone says about a page. Plain text.
public class Comment
{
    public long Id { get; set; }
    public long NodeId { get; set; }
    public Node Node { get; set; } = null!;
    public long AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public required string Text { get; set; }
    public required DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}
