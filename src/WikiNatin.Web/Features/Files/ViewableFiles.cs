using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

// Who can open a file: who can view a page that has it. An image someone put in a text they haven't saved yet is on no
// page, so only they can open it.
public static class ViewableFiles
{
    public static IQueryable<StoredFile> OnViewablePage(this WikiDbContext db, long userId) =>
        db.Files.Where(file => db.PageFiles.Any(
            page => page.FileId == file.Id && db.AccessToNode(userId, page.NodeId) != AccessLevel.None));

    // Looks at deleted pages too: a file that was ever on a page never goes back to its uploader.
    public static IQueryable<StoredFile> NotSavedYet(this WikiDbContext db, long userId) =>
        db.Files.IgnoreQueryFilters().Where(file => file.CreatedById == userId && !db.PageFiles.Any(page => page.FileId == file.Id));
}
