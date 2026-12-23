using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WikiNatin.Data;

public class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> entry)
    {
        entry.ToTable("audit_entries");
        entry.Property(e => e.ActorName).HasMaxLength(200);
        entry.Property(e => e.Action).HasConversion<string>().HasMaxLength(50);
        entry.Property(e => e.Subject).HasMaxLength(500);
        entry.Property(e => e.Details).HasMaxLength(2000);

        // To delete the old ones.
        entry.HasIndex(e => e.At);
        entry.HasOne<User>().WithMany().HasForeignKey(e => e.ActorId)
            .OnDelete(DeleteBehavior.SetNull).HasConstraintName("fk_audit_entries_users_actor_id");
    }
}
