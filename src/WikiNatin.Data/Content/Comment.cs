namespace WikiNatin.Data;

// What someone says about a page. Plain text.
public class Comment
{
    public long Id { get; set; }
    public long NodeId { get; set; }
    public Node Node { get; set; } = null!;
    // The comment this answers. That one is never a reply itself, so there is one level.
    public long? ReplyToId { get; set; }
    public Comment? ReplyTo { get; set; }
    public List<Comment> Replies { get; } = [];

    public long AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public required string Text { get; set; }
    public required DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}
