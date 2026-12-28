namespace WikiNatin.Data;

// What someone can do with a space, section or page. Each level includes the ones before it (D2).
// The numbers are used in the database.
public enum AccessLevel
{
    None = 0,
    View = 1,
    Edit = 2,
    Manage = 3,
}
