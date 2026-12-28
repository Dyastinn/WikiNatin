using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class AuditSettingsConfiguration : IEntityTypeConfiguration<AuditSettings>
{
    public void Configure(EntityTypeBuilder<AuditSettings> settings)
    {
        settings.ToTable("audit_settings", table => table.HasCheckConstraint("ck_audit_settings_only_one", "id = 1"));
        settings.Property(s => s.Id).ValueGeneratedNever();
        settings.HasData(new AuditSettings { KeepYears = 2 });
    }
}
