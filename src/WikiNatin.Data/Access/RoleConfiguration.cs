using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> role)
    {
        role.ToTable("roles", table =>
            table.HasCheckConstraint("ck_roles_all_spaces_level", "all_spaces_level BETWEEN 0 AND 3"));
        role.Property(r => r.Description).HasMaxLength(200);
        role.HasIndex(r => r.NormalizedName).HasDatabaseName("ix_roles_normalized_name").IsUnique();
    }
}
