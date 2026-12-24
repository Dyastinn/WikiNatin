using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class PageRevisionConfiguration : IEntityTypeConfiguration<PageRevision>
{
    public void Configure(EntityTypeBuilder<PageRevision> revision)
    {
        revision.ToTable("page_revisions");
        revision.Property(r => r.Title).HasMaxLength(200);

        // Two saves at the same moment can't both become revision 3.
        revision.HasIndex(r => new { r.NodeId, r.Number }).IsUnique();
        revision.HasIndex(r => r.CreatedAt);

        revision.HasQueryFilter(r => r.Node.DeletedAt == null && r.Node.Space.DeletedAt == null);
    }
}
