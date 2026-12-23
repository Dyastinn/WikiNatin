using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class PageViewConfiguration : IEntityTypeConfiguration<PageView>
{
    public void Configure(EntityTypeBuilder<PageView> view)
    {
        view.ToTable("page_views");
        view.HasKey(v => new { v.UserId, v.NodeId });
        view.HasOne<User>().WithMany().HasForeignKey(v => v.UserId).HasConstraintName("fk_page_views_users_user_id");
        view.HasQueryFilter(v => v.Node.DeletedAt == null && v.Node.Space.DeletedAt == null);
    }
}
