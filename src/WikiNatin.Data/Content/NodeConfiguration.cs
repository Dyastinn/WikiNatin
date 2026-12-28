using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class NodeConfiguration : IEntityTypeConfiguration<Node>
{
    public void Configure(EntityTypeBuilder<Node> node)
    {
        node.ToTable("nodes");
        node.Property(n => n.Title).HasMaxLength(200);

        node.HasOne(n => n.Parent).WithMany().HasForeignKey(n => n.ParentId);

        // Lists what is in a space or section in order.
        node.HasIndex(n => new { n.SpaceId, n.ParentId, n.Position });

        // For the recycle bin. Only what is deleted is in it, so it stays small.
        node.HasIndex(n => n.DeletedAt).HasFilter("deleted_at IS NOT NULL");

        // Hides what is deleted, and what is in a deleted space, from every LINQ query.
        node.HasQueryFilter(n => n.DeletedAt == null && n.Space.DeletedAt == null);
    }
}
