using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class PageFileConfiguration : IEntityTypeConfiguration<PageFile>
{
    public void Configure(EntityTypeBuilder<PageFile> file)
    {
        file.ToTable("page_files");
        file.HasKey(f => new { f.NodeId, f.FileId });
        file.HasOne(f => f.AddedBy).WithMany().HasForeignKey(f => f.AddedById);
        file.HasQueryFilter(f => f.DeletedAt == null && f.Node.DeletedAt == null && f.Node.Space.DeletedAt == null);
    }
}
