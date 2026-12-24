namespace WikiNatin.Web.Features.Permissions;

public enum ChangeAccessResult
{
    Saved,

    // There is no such place, the user can't see it, or there is no such role.
    NotFound,

    // The user can see the place, but can't manage it.
    Refused,

    // The user could no longer manage the place themselves. Nothing was changed.
    WouldLoseAccess,
}
