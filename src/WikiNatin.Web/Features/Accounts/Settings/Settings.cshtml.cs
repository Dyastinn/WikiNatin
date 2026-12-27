using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using WikiNatin.Web.Features.Files;
using WikiNatin.Web.Features.Shared;
using WikiNatin.Web.Infrastructure;

namespace WikiNatin.Web.Features.Accounts;

// Someone's own name, picture and password. With a temporary password, only the password (PasswordFilter.cs).
public class SettingsModel(
    ChangeProfileHandler changeProfile,
    ChangePasswordHandler changePassword,
    HasPasswordHandler hasPassword,
    GetUploadLimitsHandler getLimits,
    IStringLocalizer text) : PageModel
{
    public ProfileForm Profile { get; private set; } = new();

    public PasswordForm Form { get; private set; } = new();

    public PictureField Picture { get; private set; } = null!;

    public bool HasPassword { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Profile = new ProfileForm { Name = User.GetDisplayName() };
        await LoadAsync(cancellationToken);
    }

    // Each form is checked on its own, so an empty password doesn't stop a new name.
    public async Task<IActionResult> OnPostProfileAsync(
        [Bind(Prefix = nameof(Profile))] ProfileForm form, CancellationToken cancellationToken)
    {
        if (User.MustChangePassword())
        {
            return RedirectToPage();
        }

        Profile = form;
        await LoadAsync(cancellationToken);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        await using var picture = NewPicture.Open(form.Picture);
        var problem = await changeProfile.HandleAsync(
            new ChangeProfileCommand(User.GetUserId(), form.Name!, picture, form.RemovePicture), cancellationToken);
        if (problem is not null)
        {
            ModelState.AddModelError("Profile.Picture", UploadErrors.Get(text, problem.Value, Picture.Limits));
            return Page();
        }

        this.ShowMessage("Accounts.ProfileSaved");
        return RedirectToPage();
    }

    public IActionResult OnPostTheme(string? theme)
    {
        Theme.Save(Response, theme);
        this.ShowMessage("Accounts.ThemeSaved");
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostPasswordAsync(
        [Bind(Prefix = nameof(Form))] PasswordForm form, CancellationToken cancellationToken)
    {
        await OnGetAsync(cancellationToken);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var wasTemporary = User.MustChangePassword(); // Changing it also updates User.
        var result = await changePassword.HandleAsync(
            new ChangePasswordCommand(User.GetUserId(), form.CurrentPassword!, form.NewPassword!));
        switch (result)
        {
            case ChangePasswordResult.WrongPassword:
                ModelState.AddModelError("Form.CurrentPassword", text["Accounts.PasswordWrong"]);
                return Page();

            case ChangePasswordResult.SamePassword:
                ModelState.AddModelError("Form.NewPassword", text["Accounts.PasswordSame"]);
                return Page();

            case ChangePasswordResult.TooCommon:
                ModelState.AddModelError("Form.NewPassword", text["Accounts.PasswordCommon"]);
                return Page();

            default:
                this.ShowMessage("Accounts.PasswordChanged");
                return wasTemporary ? RedirectToPage("/Index") : RedirectToPage();
        }
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        HasPassword = await hasPassword.HandleAsync(new HasPasswordQuery(User.GetUserId()), cancellationToken);
        Picture = new PictureField(
            await getLimits.HandleAsync(cancellationToken), User.GetPictureId(), nameof(Profile), IsPerson: true);
    }
}
