using Microsoft.EntityFrameworkCore;

namespace WikiNatin.Data;

public class WikiDbContext(DbContextOptions<WikiDbContext> options) : DbContext(options)
{
    public DbSet<Space> Spaces => Set<Space>();

    // Each table is described in its own <Entity>Configuration class.
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WikiDbContext).Assembly);
}
