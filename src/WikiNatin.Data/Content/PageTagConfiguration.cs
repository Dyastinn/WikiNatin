using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class PageTagConfiguration : IEntityTypeConfiguration<PageTag>
{
    public void Configure(EntityTypeBuilder<PageTag> tag)
    {
        tag.ToTable("page_tags");
        tag.HasKey(t => new { t.NodeId, t.TagId });
        tag.HasQueryFilter(t => t.Node.DeletedAt == null && t.Node.Space.DeletedAt == null);
    }
}
