using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class NodeConfiguration : IEntityTypeConfiguration<Node>
{
    public void Configure(EntityTypeBuilder<Node> node)
    {
        node.ToTable("nodes");
        node.Property(n => n.Title).HasMaxLength(200);

        // Lists the pages of a space in order of title.
        node.HasIndex(n => new { n.SpaceId, n.Title });

        // Hides deleted pages, and pages of deleted spaces, from every LINQ query.
        node.HasQueryFilter(n => n.DeletedAt == null && n.Space.DeletedAt == null);
    }
}
