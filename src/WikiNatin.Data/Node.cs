namespace WikiNatin.Data;

// A page in a space. Sections will be nodes too, because both share one tree.
public class Node
{
    public long Id { get; set; }
    public long SpaceId { get; set; }
    public Space Space { get; set; } = null!;

    // The title of the newest revision, kept here so lists don't have to read revisions.
    public required string Title { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    public List<PageRevision> Revisions { get; } = [];
}
