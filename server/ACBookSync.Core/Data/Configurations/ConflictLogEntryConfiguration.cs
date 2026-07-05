using ACBookSync.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ACBookSync.Core.Data.Configurations;

public class ConflictLogEntryConfiguration : IEntityTypeConfiguration<ConflictLogEntry>
{
    public void Configure(EntityTypeBuilder<ConflictLogEntry> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedOnAdd();
        builder.Property(c => c.ConflictType).HasConversion<string>().HasMaxLength(30);

        builder.HasIndex(c => c.NodeGuid);
    }
}
