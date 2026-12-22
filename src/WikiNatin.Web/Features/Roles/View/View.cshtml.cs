using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Roles;

// Who is in a role, and what it can open.
public class ViewModel(
    GetRoleHandler getRole,
    ListMembersHandler listMembers,
    ListOtherUsersHandler listOtherUsers,
    ListRoleAccessHandler listAccess,
    ListOtherSpacesHandler listOtherSpaces,
    SetMemberHandler setMember,
    SetGrantHandler setGrant) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    [BindProperty(SupportsGet = true, Name = "a")]
    public int AccessPageNumber { get; set; } = 1;

    public RoleDetails Details { get; private set; } = null!;

    public PagedList<MemberSummary> Members { get; private set; } = null!;

    public IReadOnlyList<MemberSummary> OtherUsers { get; private set; } = [];

    // Where the role has access.
    public PagedList<RoleAccess> Access { get; private set; } = null!;

    // The spaces it can still get access to.
    public IReadOnlyList<SpaceChoice> OtherSpaces { get; private set; } = [];

    public bool IsLastAdmin { get; private set; }

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var details = await getRole.HandleAsync(new GetRoleQuery(id), cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        Details = details;
        Members = await listMembers.HandleAsync(new ListMembersQuery(id, PageNumber), cancellationToken);
        OtherUsers = await listOtherUsers.HandleAsync(new ListOtherUsersQuery(id), cancellationToken);
        Access = await listAccess.HandleAsync(new ListRoleAccessQuery(id, AccessPageNumber), cancellationToken);
        OtherSpaces = await listOtherSpaces.HandleAsync(new ListOtherSpacesQuery(id), cancellationToken);
        return Page();
    }

    public Task<IActionResult> OnPostAddMemberAsync(long id, long userId, CancellationToken cancellationToken) =>
        SetMemberAsync(new SetMemberCommand(id, userId, true), "Roles.MemberAdded", cancellationToken);

    public Task<IActionResult> OnPostRemoveMemberAsync(long id, long userId, CancellationToken cancellationToken) =>
        SetMemberAsync(new SetMemberCommand(id, userId, false), "Roles.MemberRemoved", cancellationToken);

    public async Task<IActionResult> OnPostAddAccessAsync(
        long id, long spaceId, AccessLevel level, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || level == AccessLevel.None)
        {
            return BadRequest();
        }

        var result = await setGrant.HandleAsync(
            new SetGrantCommand(User.GetUserId()!.Value, AccessPlace.ForSpace(spaceId), id, level), cancellationToken);
        if (result != ChangeAccessResult.Saved)
        {
            return NotFound(); // Admin can manage every space, so nothing else can go wrong.
        }

        this.ShowMessage("Permissions.Saved");
        return RedirectToPage(new { id });
    }

    private async Task<IActionResult> SetMemberAsync(
        SetMemberCommand command, string message, CancellationToken cancellationToken)
    {
        switch (await setMember.HandleAsync(command, cancellationToken))
        {
            case SetMemberResult.Saved:
                this.ShowMessage(message);
                return RedirectToPage(new { id = command.RoleId });
            case SetMemberResult.LastAdmin:
                IsLastAdmin = true;
                return await OnGetAsync(command.RoleId, cancellationToken);
            default:
                return NotFound();
        }
    }
}
