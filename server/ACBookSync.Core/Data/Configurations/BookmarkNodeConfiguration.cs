using ACBookSync.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ACBookSync.Core.Data.Configurations;

public class BookmarkNodeConfiguration : IEntityTypeConfiguration<BookmarkNode>
{
    public void Configure(EntityTypeBuilder<BookmarkNode> builder)
    {
        builder.HasKey(n => n.Guid);

        builder.Property(n => n.NodeType).HasConversion<string>().HasMaxLength(20);
        builder.Property(n => n.Title).HasMaxLength(500).IsRequired();
        builder.Property(n => n.Url).HasMaxLength(2048);

        // Self-FK verso il parent: Restrict per evitare cancellazioni a cascata accidentali,
        // la gestione dei figli orfani è responsabilità esplicita di SyncService.
        builder.HasOne<BookmarkNode>()
            .WithMany()
            .HasForeignKey(n => n.ParentGuid)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(n => new { n.ParentGuid, n.Position });
        builder.HasIndex(n => n.IsDeleted);
    }
}
