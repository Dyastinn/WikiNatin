using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.Web.Features.Pages;

// Which text a draft is for: a page that exists, or a new page in a space or section.
public record DraftPlace
{
    private DraftPlace()
    {
    }

    public long? PageId { get; private init; }

    public long? SpaceId { get; private init; }

    public long? SectionId { get; private init; }

    public static DraftPlace ForPage(long id) => new() { PageId = id };

    public static DraftPlace ForNewPage(long spaceId, long? sectionId) => new() { SpaceId = spaceId, SectionId = sectionId };

    // What someone needs to be able to edit, to write there.
    public AccessPlace GetAccessPlace() =>
        PageId is null ? AccessPlace.ForNew(SpaceId!.Value, SectionId) : AccessPlace.ForNode(PageId.Value);
}

public static class DraftQueries
{
    // At most one. Always asks for the user, so nobody gets someone else's draft.
    public static IQueryable<PageDraft> Of(this IQueryable<PageDraft> drafts, long userId, DraftPlace place) =>
        drafts.Where(draft => draft.UserId == userId
            && draft.PageId == place.PageId
            && draft.SpaceId == place.SpaceId
            && draft.SectionId == place.SectionId);
}
