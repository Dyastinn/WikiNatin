namespace WikiNatin.Data;

// A tag on a page. The database updates the search words of the page when this changes.
public class PageTag
{
    public long NodeId { get; set; }
    public Node Node { get; set; } = null!;
    public long TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}
