using WikiNatin.Data;

namespace WikiNatin.Web.Features.RecycleBin;

public static class DeletedItems
{
    // The sections and pages that someone deleted themselves. What was deleted together has the same time, so what only
    // went along with the section or space around it is left out. Needs a query that ignores the filters.
    public static IQueryable<Node> WhereDeletedByItself(this IQueryable<Node> nodes) => nodes
        .Where(node => node.DeletedAt != null
            && (node.Space.DeletedAt == null || node.Space.DeletedAt != node.DeletedAt)
            && (node.ParentId == null || node.Parent!.DeletedAt == null || node.Parent.DeletedAt != node.DeletedAt));
}
