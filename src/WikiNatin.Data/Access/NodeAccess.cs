namespace WikiNatin.Data;

// What a user can do with one section or page. Not a table: AccessInSpaces returns these.
public class NodeAccess
{
    public long NodeId { get; set; }
    public AccessLevel Level { get; set; }
}
