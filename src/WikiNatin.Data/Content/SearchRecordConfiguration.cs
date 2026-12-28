using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class SearchRecordConfiguration : IEntityTypeConfiguration<SearchRecord>
{
    public void Configure(EntityTypeBuilder<SearchRecord> record)
    {
        record.ToTable("search_records");
        record.Property(r => r.Id).ValueGeneratedNever();
        record.Property(r => r.Words).HasMaxLength(200);
        record.HasIndex(r => r.Words);
        record.HasIndex(r => r.SearchedOn);
        record.HasOne(r => r.OpenedPage).WithMany().HasForeignKey(r => r.OpenedPageId).OnDelete(DeleteBehavior.SetNull);
    }
}
