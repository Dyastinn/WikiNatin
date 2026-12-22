using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class FileLimitsConfiguration : IEntityTypeConfiguration<FileLimits>
{
    public void Configure(EntityTypeBuilder<FileLimits> limits)
    {
        limits.ToTable("file_limits", table => table.HasCheckConstraint("ck_file_limits_only_one", "id = 1"));
        limits.Property(l => l.Id).ValueGeneratedNever();
        limits.Property(l => l.Types).HasMaxLength(500);

        // The start values. They leave out what can run in a browser or carry macros: html, svg, and the old doc, xls and ppt.
        limits.HasData(new FileLimits
        {
            MaxMegabytes = 20,
            MaxFiles = 100,
            Types = "png jpg jpeg gif webp pdf docx xlsx pptx odt ods odp txt md csv log zip 7z",
        });
    }
}
