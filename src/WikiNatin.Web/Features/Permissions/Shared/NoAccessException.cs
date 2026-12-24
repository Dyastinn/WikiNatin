namespace WikiNatin.Web.Features.Permissions;

// An exception and not a result, so a page that forgets to look at the answer can't go on by accident.
public class NoAccessException(bool canView) : Exception("The user has no access to this.")
{
    public bool CanView { get; } = canView;
}
