using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class PageDraftConfiguration : IEntityTypeConfiguration<PageDraft>
{
    public void Configure(EntityTypeBuilder<PageDraft> draft)
    {
        draft.ToTable("page_drafts");
        draft.Property(d => d.Title).HasMaxLength(200);

        draft.HasOne<User>().WithMany().HasForeignKey(d => d.UserId);
        draft.HasOne<Node>().WithMany().HasForeignKey(d => d.PageId);
        draft.HasOne<Space>().WithMany().HasForeignKey(d => d.SpaceId);
        draft.HasOne<Node>().WithMany().HasForeignKey(d => d.SectionId);

        // One draft per person for each page, and for a new page in each place. Empty columns count as equal.
        draft.HasIndex(d => new { d.UserId, d.PageId, d.SpaceId, d.SectionId }).IsUnique().AreNullsDistinct(false);
    }
}
