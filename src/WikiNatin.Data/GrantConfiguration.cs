using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class GrantConfiguration : IEntityTypeConfiguration<Grant>
{
    public void Configure(EntityTypeBuilder<Grant> grant)
    {
        grant.ToTable("grants", table =>
        {
            table.HasCheckConstraint("ck_grants_one_place", "num_nonnulls(space_id, node_id) = 1");
            table.HasCheckConstraint("ck_grants_level", "level BETWEEN 1 AND 3");
        });

        // Deleting a role deletes its grants.
        grant.HasOne<Role>().WithMany().HasForeignKey(g => g.RoleId);
        grant.HasOne<Space>().WithMany().HasForeignKey(g => g.SpaceId);
        grant.HasOne<Node>().WithMany().HasForeignKey(g => g.NodeId);

        // One level for each role in a place. Empty columns count as equal.
        grant.HasIndex(g => new { g.RoleId, g.SpaceId, g.NodeId }).IsUnique().AreNullsDistinct(false);
    }
}
