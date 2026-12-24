using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class PinnedItemConfiguration : IEntityTypeConfiguration<PinnedItem>
{
    public void Configure(EntityTypeBuilder<PinnedItem> pinned)
    {
        pinned.ToTable("pinned_items");
        pinned.HasKey(p => p.NodeId);
        pinned.HasOne(p => p.Node).WithOne().HasForeignKey<PinnedItem>(p => p.NodeId);
        pinned.HasQueryFilter(p => p.Node.DeletedAt == null && p.Node.Space.DeletedAt == null);
    }
}
