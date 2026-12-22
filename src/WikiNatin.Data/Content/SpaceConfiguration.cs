using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class SpaceConfiguration : IEntityTypeConfiguration<Space>
{
    public void Configure(EntityTypeBuilder<Space> space)
    {
        space.Property(s => s.Name).HasMaxLength(200);
        space.Property(s => s.Slug).HasMaxLength(200);
        space.HasIndex(s => s.Slug).IsUnique();

        // Hides deleted spaces from every LINQ query. Raw SQL must filter them itself.
        space.HasQueryFilter(s => s.DeletedAt == null);
    }
}
