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

    public static AccessPlace ForNode(long id) => new() { NodeId = id };
}
