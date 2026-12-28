using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class FavoriteConfiguration : IEntityTypeConfiguration<Favorite>
{
    public void Configure(EntityTypeBuilder<Favorite> favorite)
    {
        favorite.ToTable("favorites");
        favorite.HasKey(f => new { f.UserId, f.NodeId });
        favorite.HasOne<User>().WithMany().HasForeignKey(f => f.UserId).HasConstraintName("fk_favorites_users_user_id");
        favorite.HasQueryFilter(f => f.Node.DeletedAt == null && f.Node.Space.DeletedAt == null);
    }
}
