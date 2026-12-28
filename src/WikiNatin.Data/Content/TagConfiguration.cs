using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> tag)
    {
        tag.ToTable("tags");
        tag.Property(t => t.Name).HasMaxLength(25);
        tag.Property(t => t.Key).HasComputedColumnSql("lower(name)", stored: true);
        tag.HasIndex(t => t.Key).IsUnique();
    }
}
