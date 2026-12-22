using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Roles;

// What a role can open, and who is in it. Only Admin sees the first part, because it names every space.
public class ViewModel(
    GetRoleHandler getRole,
    ListRoleSpacesHandler listSpaces,
    ListRoleItemsHandler listItems,
    SetRoleAccessHandler setRoleAccess,
    SetGrantsHandler setGrants,
    ListMembersHandler listMembers,
    ListOtherUsersHandler listOtherUsers,
    SetMemberHandler setMember) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "s")]
    public int SpacePageNumber { get; set; } = 1;

    [BindProperty(SupportsGet = true, Name = "i")]
    public int ItemPageNumber { get; set; } = 1;

    [BindProperty(SupportsGet = true, Name = "p")]
    public int PageNumber { get; set; } = 1;

    // Who to look for, to add to the role.
    [BindProperty(SupportsGet = true, Name = "add")]
    public string? AddWords { get; set; }

    public RoleDetails Details { get; private set; } = null!;

    public bool ShowsAccess => User.IsAdmin() && !Details.IsAdmin;

    public PagedList<RoleSpace> Spaces { get; private set; } = null!;

    // The sections and pages the role was added to.
    public PagedList<RoleItem> Items { get; private set; } = null!;

    public PagedList<MemberSummary> Members { get; private set; } = null!;

    // Null when nobody is looked for.
    public OtherUsers? OtherUsers { get; private set; }

    public bool IsLastAdmin { get; private set; }

    private long UserId => User.GetUserId()!.Value;

    public async Task<IActionResult> OnGetAsync(long id, CancellationToken cancellationToken)
    {
        var details = await getRole.HandleAsync(new GetRoleQuery(id), cancellationToken);
        if (details is null)
        {
            return NotFound();
        }

        if (!details.CanBeChangedBy(User))
        {
            return Forbid();
        }

        Details = details;
        if (ShowsAccess)
        {
            Spaces = await listSpaces.HandleAsync(new ListRoleSpacesQuery(id, SpacePageNumber), cancellationToken);
            Items = await listItems.HandleAsync(new ListRoleItemsQuery(id, ItemPageNumber), cancellationToken);
        }

        Members = await listMembers.HandleAsync(new ListMembersQuery(id, PageNumber), cancellationToken);
        if (!string.IsNullOrWhiteSpace(AddWords))
        {
            OtherUsers = await listOtherUsers.HandleAsync(
                new ListOtherUsersQuery(id, AddWords, User.IsAdmin()), cancellationToken);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAccessAsync(long id, RoleAccessForm form, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest();
        }

        var command = new SetRoleAccessCommand(
            UserId, id, form.AllSpaces, form.Spaces, form.CanCreateSpaces, form.CanManageUsers);
        switch (await setRoleAccess.HandleAsync(command, cancellationToken))
        {
            case ChangeAccessResult.Saved:
                this.ShowMessage("Roles.AccessSaved");
                return RedirectToPage(new { id, s = SpacePageNumber });
            case ChangeAccessResult.Refused:
                return Forbid();
            default:
                return NotFound();
        }
    }

    // Takes the role off a section or page. Like the rest of what a role can open, only for Admin.
    public async Task<IActionResult> OnPostRemoveItemAsync(long id, long itemId, CancellationToken cancellationToken)
    {
        if (!User.IsAdmin())
        {
            return Forbid();
        }

        var role = new LevelChoice { Id = id, Level = AccessLevel.None, Before = AccessLevel.View };
        var command = new SetGrantsCommand(UserId, AccessPlace.ForNode(itemId), [role]);
        if (await setGrants.HandleAsync(command, cancellationToken) != ChangeAccessResult.Saved)
        {
            return NotFound(); // Admin can manage everything, so nothing else can go wrong.
        }

        this.ShowMessage("Roles.AccessRemoved");
        return RedirectToPage(new { id });
    }

    public Task<IActionResult> OnPostAddMemberAsync(long id, long userId, CancellationToken cancellationToken) =>
        SetMemberAsync(new SetMemberCommand(id, userId, true, UserId), "Roles.MemberAdded", cancellationToken);

    public Task<IActionResult> OnPostRemoveMemberAsync(long id, long userId, CancellationToken cancellationToken) =>
        SetMemberAsync(new SetMemberCommand(id, userId, false, UserId), "Roles.MemberRemoved", cancellationToken);

    private async Task<IActionResult> SetMemberAsync(
        SetMemberCommand command, string message, CancellationToken cancellationToken)
    {
        switch (await setMember.HandleAsync(command, cancellationToken))
        {
            case SetUserRolesResult.Saved:
                this.ShowMessage(message);
                return RedirectToPage(null, null, new { id = command.RoleId }, "people");
            case SetUserRolesResult.LastAdmin:
                IsLastAdmin = true;
                return await OnGetAsync(command.RoleId, cancellationToken);
            case SetUserRolesResult.Refused:
                return Forbid();
            default:
                return NotFound();
        }
    }
}
