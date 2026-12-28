using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class PageTemplateConfiguration : IEntityTypeConfiguration<PageTemplate>
{
    public void Configure(EntityTypeBuilder<PageTemplate> template)
    {
        template.ToTable("page_templates");
        template.Property(t => t.Name).HasMaxLength(100);
        template.HasIndex(t => t.Name).IsUnique();
    }
}
