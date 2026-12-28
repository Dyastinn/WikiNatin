using WikiNatin.Data;

namespace WikiNatin.Web.Features.Audit;

// The buttons above the log. The name is in the address, as ?show=people. An action in no group is only under All.
public static class AuditGroups
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyCollection<AuditAction>> All =
        new Dictionary<string, IReadOnlyCollection<AuditAction>>
        {
            ["access"] = [AuditAction.AccessChanged, AuditAction.RoleAccessChanged, AuditAction.ItemMoved, AuditAction.UserRolesChanged],
            ["deleted"] =
            [
                AuditAction.SpaceDeleted, AuditAction.SectionDeleted, AuditAction.PageDeleted, AuditAction.FileDeleted,
                AuditAction.CommentDeleted, AuditAction.TemplateDeleted, AuditAction.RoleDeleted, AuditAction.SearchesDeleted,
                AuditAction.SpaceRestored, AuditAction.SectionRestored, AuditAction.PageRestored,
                AuditAction.ItemsExpired,
            ],
            ["people"] =
            [
                AuditAction.UserCreated, AuditAction.UserChanged, AuditAction.UserDisabled, AuditAction.UserEnabled,
                AuditAction.PasswordReset, AuditAction.CompanyLoginConnected, AuditAction.CompanyLoginDisconnected,
                AuditAction.UserRolesChanged, AuditAction.RoleCreated, AuditAction.RoleChanged, AuditAction.RoleDeleted,
            ],
            ["settings"] =
            [
                AuditAction.UploadLimitsChanged, AuditAction.WordListChanged, AuditAction.TemplateSaved,
                AuditAction.AuditSettingsChanged, AuditAction.RecycleBinSettingsChanged,
            ],
            ["exports"] = [AuditAction.PagesExported, AuditAction.SearchesExported, AuditAction.AuditExported],
        };
}
