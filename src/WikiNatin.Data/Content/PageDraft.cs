namespace WikiNatin.Data;

// Text someone is writing and hasn't saved yet. Only they see it.
public class PageDraft
{
    public long Id { get; set; }
    public long UserId { get; set; }

    // The page being edited. Empty for a new page, which has a place instead.
    public long? PageId { get; set; }

    // Where the new page will be. Without a section, the top level of the space.
    public long? SpaceId { get; set; }
    public long? SectionId { get; set; }

    // The revision the person started from. 0 for a new page.
    public required int RevisionNumber { get; set; }

    // Can be empty, because people often write the title last.
    public required string Title { get; set; }

    // Always cleaned by PageContentReader before it is saved.
    public required string Html { get; set; }

    // Attachments that were uploaded and not saved with the page yet.
    public required long[] FileIds { get; set; }

    // All tags the page will have, also the ones it has already.
    public required string[] TagNames { get; set; }

    public required DateTimeOffset UpdatedAt { get; set; }
}
