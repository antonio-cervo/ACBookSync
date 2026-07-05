using ACBookSync.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ACBookSync.Core.Data;

public class AcBookSyncDbContext(DbContextOptions<AcBookSyncDbContext> options) : DbContext(options)
{
    public DbSet<BookmarkNode> Nodes => Set<BookmarkNode>();

    public DbSet<ChangelogEntry> ChangelogEntries => Set<ChangelogEntry>();

    public DbSet<Device> Devices => Set<Device>();

    public DbSet<ConflictLogEntry> ConflictLog => Set<ConflictLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AcBookSyncDbContext).Assembly);
    }
}
