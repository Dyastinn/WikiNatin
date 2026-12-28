using NpgsqlTypes;

namespace WikiNatin.Data;

// The words of the newest version of a page, ready to search. The database fills it in when a version is saved.
public class PageSearch
{
    public long NodeId { get; set; }
    public required NpgsqlTsVector SearchVector { get; set; }
}
