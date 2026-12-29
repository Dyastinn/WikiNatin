namespace WikiNatin.Web.Infrastructure;

// The version that is out and newer than this one, or null. UpdateCheck sets it, and Admins see it as a badge.
// Only in memory: after a restart, it is found again within minutes.
public class NewVersion
{
    private volatile string? number;

    public string? Number
    {
        get => number;
        set => number = value;
    }
}
