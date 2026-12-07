using ACBookSync.Core.Data;
using ACBookSync.Core.Dtos;
using ACBookSync.Core.Enums;
using ACBookSync.Core.Services;
using ACBookSync.Server.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ACBookSync.Server.Tests;

/// <summary>
/// Test delle protezioni contro la perdita di preferiti: cancellazione a cascata limitata a
/// ciò che il client conosce, ripristino con Move, titoli vuoti, adozione dei nodi esistenti.
/// </summary>
public class SyncServiceSafetyTests
{
    private static async Task<(AcBookSyncDbContext Db, SyncService Sync)> CreateSutAsync(SqliteInMemoryDbContextFactory factory)
    {
        var db = factory.CreateContext();
        var clock = new FakeClock();
        await DbInitializer.InitializeAsync(db, clock, adminSeedToken: null, adminResetToken: null, NullLogger.Instance);
        return (db, new SyncService(db, new ConflictResolver(), clock, NullLogger<SyncService>.Instance));
    }

    private static async Task<Guid> CreateAsync(SyncService sync, Guid deviceId, Guid parentGuid, NodeType type, string title, string? url = null)
    {
        var result = await sync.ApplyChangesAsync(deviceId, [new NodeChangeDto
        {
            Operation = ChangeOperation.Create,
            ClientChangeId = Guid.NewGuid(),
            ParentGuid = parentGuid,
            NodeType = type,
            Title = title,
            Url = url
        }]);
        Assert.Equal(AckStatus.Created, result.Acks[0].Status);
        return result.Acks[0].AssignedGuid!.Value;
    }

    private static NodeChangeDto Delete(Guid nodeGuid, List<Guid>? knownDescendants) => new()
    {
        Operation = ChangeOperation.Delete,
        ClientChangeId = Guid.NewGuid(),
        NodeGuid = nodeGuid,
        KnownDescendantGuids = knownDescendants
    };

    [Fact]
    public async Task DeleteConDiscendentiNoti_CancellaSoloQuelliESalvaGliAltriNelParent()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, sync) = await CreateSutAsync(factory);
        var device = Guid.NewGuid();

        var folder = await CreateAsync(sync, device, WellKnownGuids.Toolbar, NodeType.Folder, "Varie");
        var sub = await CreateAsync(sync, device, folder, NodeType.Folder, "Sotto");
        var known = await CreateAsync(sync, device, folder, NodeType.Bookmark, "Noto", "https://noto.example");
        var knownDeep = await CreateAsync(sync, device, sub, NodeType.Bookmark, "Noto profondo", "https://deep.example");
        var unknown = await CreateAsync(sync, device, folder, NodeType.Bookmark, "Sconosciuto", "https://x.example");
        var unknownDeep = await CreateAsync(sync, device, sub, NodeType.Bookmark, "Sconosciuto profondo", "https://y.example");

        var result = await sync.ApplyChangesAsync(device, [Delete(folder, [sub, known, knownDeep])]);
        Assert.Equal(AckStatus.Deleted, result.Acks[0].Status);

        foreach (var guid in new[] { folder, sub, known, knownDeep })
        {
            Assert.True((await db.Nodes.SingleAsync(n => n.Guid == guid)).IsDeleted);
        }

        foreach (var guid in new[] { unknown, unknownDeep })
        {
            var node = await db.Nodes.SingleAsync(n => n.Guid == guid);
            Assert.False(node.IsDeleted);
            Assert.Equal(WellKnownGuids.Toolbar, node.ParentGuid);
        }

        var rescuedPositions = await db.Nodes.Where(n => n.Guid == unknown || n.Guid == unknownDeep).Select(n => n.Position).ToListAsync();
        Assert.Equal(2, rescuedPositions.Distinct().Count());

        // Gli altri device devono ricevere lo spostamento, non una cancellazione.
        var moves = await db.ChangelogEntries.CountAsync(c => (c.NodeGuid == unknown || c.NodeGuid == unknownDeep) && c.Operation == ChangeOperation.Move);
        Assert.Equal(2, moves);
    }

    [Fact]
    public async Task DeleteSenzaDiscendentiNoti_MantieneLaCascataCompleta()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, sync) = await CreateSutAsync(factory);
        var device = Guid.NewGuid();

        var folder = await CreateAsync(sync, device, WellKnownGuids.Toolbar, NodeType.Folder, "Varie");
        var child = await CreateAsync(sync, device, folder, NodeType.Bookmark, "Figlio", "https://f.example");

        await sync.ApplyChangesAsync(device, [Delete(folder, null)]);

        Assert.True((await db.Nodes.SingleAsync(n => n.Guid == child)).IsDeleted);
    }

    [Fact]
    public async Task MoveDiUnNodoCancellato_LoRipristina()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, sync) = await CreateSutAsync(factory);
        var device = Guid.NewGuid();

        var folder = await CreateAsync(sync, device, WellKnownGuids.Toolbar, NodeType.Folder, "Vecchia");
        var bookmark = await CreateAsync(sync, device, folder, NodeType.Bookmark, "Link", "https://l.example");
        await sync.ApplyChangesAsync(device, [Delete(folder, null)]);

        var result = await sync.ApplyChangesAsync(Guid.NewGuid(), [new NodeChangeDto
        {
            Operation = ChangeOperation.Move,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = bookmark,
            ParentGuid = WellKnownGuids.Other,
            ClientKnownParentGuid = folder
        }]);

        Assert.Equal(AckStatus.Moved, result.Acks[0].Status);
        var node = await db.Nodes.SingleAsync(n => n.Guid == bookmark);
        Assert.False(node.IsDeleted);
        Assert.Null(node.DeletedAt);
        Assert.Equal(WellKnownGuids.Other, node.ParentGuid);
    }

    [Fact]
    public async Task CreateConTitoloVuoto_VieneAccettato()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, sync) = await CreateSutAsync(factory);

        var result = await sync.ApplyChangesAsync(Guid.NewGuid(), [new NodeChangeDto
        {
            Operation = ChangeOperation.Create,
            ClientChangeId = Guid.NewGuid(),
            ParentGuid = WellKnownGuids.Toolbar,
            NodeType = NodeType.Bookmark,
            Title = null,
            Url = "https://solo-icona.example"
        }]);

        Assert.Equal(AckStatus.Created, result.Acks[0].Status);
        Assert.Equal(string.Empty, (await db.Nodes.SingleAsync(n => n.Guid == result.Acks[0].AssignedGuid)).Title);
    }

    [Fact]
    public async Task CreateConAdozione_RiusaIlNodoUgualeNonEscluso()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, sync) = await CreateSutAsync(factory);
        var device = Guid.NewGuid();
        var existing = await CreateAsync(sync, device, WellKnownGuids.Toolbar, NodeType.Bookmark, "Doppio", "https://d.example");

        NodeChangeDto AdoptingCreate(List<Guid> except) => new()
        {
            Operation = ChangeOperation.Create,
            ClientChangeId = Guid.NewGuid(),
            ParentGuid = WellKnownGuids.Toolbar,
            NodeType = NodeType.Bookmark,
            Title = "Doppio",
            Url = "https://d.example",
            AdoptExistingExcept = except
        };

        var adopted = await sync.ApplyChangesAsync(device, [AdoptingCreate([])]);
        Assert.Equal(AckStatus.Adopted, adopted.Acks[0].Status);
        Assert.Equal(existing, adopted.Acks[0].AssignedGuid);

        // Il nodo uguale è già collegato a un altro preferito locale: se ne crea uno nuovo.
        var created = await sync.ApplyChangesAsync(device, [AdoptingCreate([existing])]);
        Assert.Equal(AckStatus.Created, created.Acks[0].Status);
        Assert.NotEqual(existing, created.Acks[0].AssignedGuid);

        Assert.Equal(2, await db.Nodes.CountAsync(n => n.Title == "Doppio" && !n.IsDeleted));
    }
}
