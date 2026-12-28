namespace WikiNatin.Data;

// One saved version of a page. The highest number is the current one.
public class PageRevision
{
    public long Id { get; set; }
    public long NodeId { get; set; }
    public Node Node { get; set; } = null!;
    public required int Number { get; set; }
    public required string Title { get; set; }

    // Always cleaned by PageContentReader before it is saved.
    public required string Html { get; set; }

    // The same text without tags, for search.
    public required string PlainText { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }

    // The user who saved it. Empty for versions from before accounts.
    public long? AuthorId { get; set; }
    public User? Author { get; set; }
}
