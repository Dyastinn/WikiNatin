using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace WikiNatin.Data;

// Users and Roles come from Identity.
public class WikiDbContext(DbContextOptions<WikiDbContext> options)
    : IdentityDbContext<User, Role, long>(options), IDataProtectionKeyContext
{
    public DbSet<Space> Spaces => Set<Space>();
    public DbSet<Node> Nodes => Set<Node>();
    public DbSet<PageRevision> PageRevisions => Set<PageRevision>();
    public DbSet<PageDraft> PageDrafts => Set<PageDraft>();

    // The keys for the sign-in cookie and the forms.
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    // Each table is described in its own <Entity>Configuration class.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WikiDbContext).Assembly);

        // Identity's own tables, with names like ours. It would call them AspNetUserRoles and so on.
        modelBuilder.Entity<IdentityUserRole<long>>().ToTable("user_roles");
        modelBuilder.Entity<IdentityUserClaim<long>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityUserLogin<long>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<long>>().ToTable("user_tokens");
        modelBuilder.Entity<IdentityRoleClaim<long>>().ToTable("role_claims");
    }
}
