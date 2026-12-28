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
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<PinnedItem> PinnedItems => Set<PinnedItem>();
    public DbSet<PageView> PageViews => Set<PageView>();
    public DbSet<PageTemplate> PageTemplates => Set<PageTemplate>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<SearchRecord> SearchRecords => Set<SearchRecord>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<AuditSettings> AuditSettings => Set<AuditSettings>();
    public DbSet<RecycleBinSettings> RecycleBinSettings => Set<RecycleBinSettings>();
    public DbSet<StoredFile> Files => Set<StoredFile>();
    public DbSet<PageFile> PageFiles => Set<PageFile>();
    public DbSet<FileLimits> FileLimits => Set<FileLimits>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<PageTag> PageTags => Set<PageTag>();
    public DbSet<PageSearch> PageSearch => Set<PageSearch>();
    public DbSet<SearchWord> SearchWords => Set<SearchWord>();
    public DbSet<SpellingVariant> SpellingVariants => Set<SpellingVariant>();
    public DbSet<Grant> Grants => Set<Grant>();

    // The keys for the sign-in cookie and the forms.
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    // The access check (docs/design/permissions.md). These are functions in the database, for use inside a query.
    // Admin can do everything. What is deleted or doesn't exist gives None, also for Admin.
    public AccessLevel AccessToSpace(long userId, long spaceId) => throw new NotSupportedException();

    public AccessLevel AccessToNode(long userId, long nodeId) => throw new NotSupportedException();

    // Every section and page the user can at least view. Without a space, in all of them.
    public IQueryable<NodeAccess> AccessInSpaces(long userId, long? spaceId) =>
        FromExpression(() => AccessInSpaces(userId, spaceId));

    // A section or page and everything in it, at every level. Also what is deleted, and what someone can't view.
    public IQueryable<NodeInside> NodeAndInside(long nodeId) => FromExpression(() => NodeAndInside(nodeId));

    // Each table is described in its own <Entity>Configuration class.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WikiDbContext).Assembly);

        // For words that look alike (SearchWord).
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.HasPostgresExtension("fuzzystrmatch");

        modelBuilder.HasDbFunction(typeof(WikiDbContext).GetMethod(nameof(AccessToSpace))!).HasName("access_to_space");
        modelBuilder.HasDbFunction(typeof(WikiDbContext).GetMethod(nameof(AccessToNode))!).HasName("access_to_node");
        modelBuilder.HasDbFunction(typeof(WikiDbContext).GetMethod(nameof(AccessInSpaces))!).HasName("access_in_spaces");
        modelBuilder.Entity<NodeAccess>().HasNoKey().ToTable((string?)null);
        modelBuilder.HasDbFunction(typeof(WikiDbContext).GetMethod(nameof(NodeAndInside))!).HasName("node_and_inside");
        modelBuilder.Entity<NodeInside>().HasNoKey().ToTable((string?)null);

        // Identity's own tables, with names like ours. It would call them AspNetUserRoles and so on.
        modelBuilder.Entity<IdentityUserRole<long>>().ToTable("user_roles");
        modelBuilder.Entity<IdentityUserClaim<long>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityUserLogin<long>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<long>>().ToTable("user_tokens");
        modelBuilder.Entity<IdentityRoleClaim<long>>().ToTable("role_claims");
    }
}
