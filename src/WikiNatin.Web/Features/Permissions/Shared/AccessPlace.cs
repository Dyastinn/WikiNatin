namespace WikiNatin.Web.Features.Permissions;

// Something a role can get access to: a space, or a section or page.
public record AccessPlace
{
    private AccessPlace()
    {
    }

    public long? SpaceId { get; private init; }

    public long? NodeId { get; private init; }

    public static AccessPlace ForSpace(long id) => new() { SpaceId = id };

    // Where something new goes. Without a section, the top level of the space.
    public static AccessPlace ForNew(long spaceId, long? sectionId) => sectionId is null ? ForSpace(spaceId) : ForNode(sectionId.Value);

    public static AccessPlace ForNode(long id) => new() { NodeId = id };
}
