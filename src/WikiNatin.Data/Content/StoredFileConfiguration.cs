using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> file)
    {
        file.ToTable("files");
        file.Property(f => f.Name).HasMaxLength(200);
        file.Property(f => f.StorageKey).HasMaxLength(32);
        file.Property(f => f.ContentType).HasMaxLength(100);
        file.HasIndex(f => f.StorageKey).IsUnique();
        file.HasOne<User>().WithMany().HasForeignKey(f => f.CreatedById);
    }
}
