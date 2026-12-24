using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class RecycleBinSettingsConfiguration : IEntityTypeConfiguration<RecycleBinSettings>
{
    public void Configure(EntityTypeBuilder<RecycleBinSettings> settings)
    {
        settings.ToTable("recycle_bin_settings", table => table.HasCheckConstraint("ck_recycle_bin_settings_only_one", "id = 1"));
        settings.Property(s => s.Id).ValueGeneratedNever();
        settings.HasData(new RecycleBinSettings { KeepDays = 90 });
    }
}
