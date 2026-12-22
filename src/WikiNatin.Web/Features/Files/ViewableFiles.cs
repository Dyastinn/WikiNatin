using Microsoft.EntityFrameworkCore;
using WikiNatin.Data;

namespace WikiNatin.Web.Features.Files;

// Who can open a file: who can view a page that has it, or the space it is the picture of. Everyone signed in can open
// the picture of a person. An image someone put in a text they haven't saved yet is on no page, so only they can.
public static class ViewableFiles
{
    public static IQueryable<StoredFile> OnViewablePage(this WikiDbContext db, long userId) =>
        db.Files.Where(file => db.PageFiles.Any(
            page => page.FileId == file.Id && db.AccessToNode(userId, page.NodeId) != AccessLevel.None));

    public static IQueryable<StoredFile> OnViewableSpace(this WikiDbContext db, long userId) =>
        db.Files.Where(file => db.Spaces.Any(
            space => space.PictureId == file.Id && db.AccessToSpace(userId, space.Id) != AccessLevel.None));

    public static IQueryable<StoredFile> OfPeople(this WikiDbContext db) =>
        db.Files.Where(file => db.Users.Any(user => user.PictureId == file.Id));

    // Looks at deleted pages and spaces too: a file that was ever on a page never goes back to its uploader.
    public static IQueryable<StoredFile> NotSavedYet(this WikiDbContext db, long userId) =>
        db.Files.IgnoreQueryFilters().Where(file => file.CreatedById == userId
            && !db.PageFiles.Any(page => page.FileId == file.Id)
            && !db.Spaces.Any(space => space.PictureId == file.Id)
            && !db.Users.Any(user => user.PictureId == file.Id));
}
