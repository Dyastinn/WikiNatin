using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class PageSearchConfiguration : IEntityTypeConfiguration<PageSearch>
{
    public void Configure(EntityTypeBuilder<PageSearch> search)
    {
        search.ToTable("page_search");
        search.HasKey(s => s.NodeId);
        search.HasOne<Node>().WithOne().HasForeignKey<PageSearch>(s => s.NodeId);

        // Made for words: finds the pages with a word without reading every page.
        search.HasIndex(s => s.SearchVector).HasMethod("gin");
    }
}
