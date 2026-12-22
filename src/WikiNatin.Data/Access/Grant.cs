namespace WikiNatin.Data;

// Gives a role access to a space, or to a section or page. It also counts for everything inside,
// up to the first private section or page.
public class Grant
{
    public long Id { get; set; }
    public long RoleId { get; set; }

    // One of these two is filled in.
    public long? SpaceId { get; set; }
    public long? NodeId { get; set; }

    // Never None. Without access, there is no grant.
    public required AccessLevel Level { get; set; }
}
