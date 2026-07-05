using ACBookSync.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ACBookSync.Core.Data.Configurations;

public class ChangelogEntryConfiguration : IEntityTypeConfiguration<ChangelogEntry>
{
    public void Configure(EntityTypeBuilder<ChangelogEntry> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedOnAdd();

        builder.Property(c => c.Operation).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.PayloadSnapshot).IsRequired();

        builder.HasIndex(c => c.NodeGuid);

        // Indice univoco filtrato: garantisce idempotenza per (device, clientChangeId)
        // senza impedire più entry con ClientChangeId nullo (es. operazioni di sistema).
        builder.HasIndex(c => new { c.DeviceOriginId, c.ClientChangeId })
            .IsUnique()
            .HasFilter("ClientChangeId IS NOT NULL");
    }
}
