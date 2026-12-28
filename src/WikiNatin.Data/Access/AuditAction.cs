namespace WikiNatin.Data;

// Saved by name, so the order can change but the names can't. Each has a text, Audit.<name> in AuditText.resx.
public enum AuditAction
{
    AccessChanged,
    RoleAccessChanged,
    ItemMoved,

    SpaceDeleted,
    SectionDeleted,
    PageDeleted,
    FileDeleted,
    CommentDeleted,
    TemplateDeleted,
    SpaceRestored,
    SectionRestored,
    PageRestored,
    ItemsExpired,

    UserCreated,
    UserChanged,
    UserDisabled,
    UserEnabled,
    PasswordReset,
    CompanyLoginConnected,
    CompanyLoginDisconnected,
    UserRolesChanged,
    RoleCreated,
    RoleChanged,
    RoleDeleted,

    UploadLimitsChanged,
    WordListChanged,
    TemplateSaved,
    PagesExported,
    SearchesExported,
    SearchesDeleted,
    AuditExported,
    AuditSettingsChanged,
    RecycleBinSettingsChanged,
}
