namespace WikiNatin.Data;

// A file on a page. A copy of the page has the same file, so it is stored once and still opens when the
// original page is deleted. Who can view one of its pages can open the file.
public class PageFile
{
    public long NodeId { get; set; }
    public Node Node { get; set; } = null!;
    public long FileId { get; set; }
    public StoredFile File { get; set; } = null!;

    // An image in the text of the page, now or in an older version. Not listed as an attachment.
    public bool IsInText { get; set; }

    public required DateTimeOffset AddedAt { get; set; }
    public long AddedById { get; set; }
    public User AddedBy { get; set; } = null!;

    public DateTimeOffset? DeletedAt { get; set; }
}
