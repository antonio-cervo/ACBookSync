using ACBookSync.Core.Data;
using ACBookSync.Core.Dtos;
using ACBookSync.Core.Enums;
using ACBookSync.Core.Services;
using ACBookSync.Server.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ACBookSync.Server.Tests;

public class SyncServiceTests
{
    private static async Task<(AcBookSyncDbContext Db, FakeClock Clock, SyncService Sync)> CreateSutAsync(SqliteInMemoryDbContextFactory factory)
    {
        var db = factory.CreateContext();
        var clock = new FakeClock();
        await DbInitializer.InitializeAsync(db, clock, adminSeedToken: null, adminResetToken: null, NullLogger.Instance);

        var sync = new SyncService(db, new ConflictResolver(), clock, NullLogger<SyncService>.Instance);
        return (db, clock, sync);
    }

    private static NodeChangeDto CreateBookmark(Guid parentGuid, string title, string url, Guid clientChangeId) => new()
    {
        Operation = ChangeOperation.Create,
        ClientChangeId = clientChangeId,
        ClientProvisionalId = clientChangeId.ToString(),
        ParentGuid = parentGuid,
        NodeType = NodeType.Bookmark,
        Title = title,
        Url = url
    };

    [Fact]
    public async Task LastWriteWinsSemplice_CreateEUpdate_AggiornaTitoloConTimestampServer()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, clock, sync) = await CreateSutAsync(factory);
        var deviceId = Guid.NewGuid();

        var createResult = await sync.ApplyChangesAsync(deviceId, [CreateBookmark(WellKnownGuids.Toolbar, "Originale", "https://example.com", Guid.NewGuid())]);
        var nodeGuid = createResult.Acks[0].AssignedGuid!.Value;

        clock.Advance(TimeSpan.FromMinutes(5));

        var updateResult = await sync.ApplyChangesAsync(deviceId, [new NodeChangeDto
        {
            Operation = ChangeOperation.Update,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = nodeGuid,
            Title = "Aggiornato"
        }]);

        Assert.Equal(AckStatus.Updated, updateResult.Acks[0].Status);

        var node = await db.Nodes.SingleAsync(n => n.Guid == nodeGuid);
        Assert.Equal("Aggiornato", node.Title);
        Assert.Equal(clock.UtcNow, node.LastModified);
    }

    [Fact]
    public async Task UpdateVsDelete_ModificaSuNodoEliminato_RipristinaIlNodo()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, clock, sync) = await CreateSutAsync(factory);
        var deviceId = Guid.NewGuid();

        var createResult = await sync.ApplyChangesAsync(deviceId, [CreateBookmark(WellKnownGuids.Toolbar, "Da eliminare", "https://example.com", Guid.NewGuid())]);
        var nodeGuid = createResult.Acks[0].AssignedGuid!.Value;

        await sync.ApplyChangesAsync(deviceId, [new NodeChangeDto { Operation = ChangeOperation.Delete, ClientChangeId = Guid.NewGuid(), NodeGuid = nodeGuid }]);

        var updateResult = await sync.ApplyChangesAsync(deviceId, [new NodeChangeDto
        {
            Operation = ChangeOperation.Update,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = nodeGuid,
            Title = "Resuscitato"
        }]);

        Assert.Equal(AckStatus.UpdatedAndRestored, updateResult.Acks[0].Status);

        var node = await db.Nodes.SingleAsync(n => n.Guid == nodeGuid);
        Assert.False(node.IsDeleted);
        Assert.Equal("Resuscitato", node.Title);
    }

    [Fact]
    public async Task MoveConflict_DueDeviceSpostanoLoStessoNodo_LoggaIlConflittoEVinceLUltimo()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, clock, sync) = await CreateSutAsync(factory);
        var deviceA = Guid.NewGuid();
        var deviceB = Guid.NewGuid();

        var createResult = await sync.ApplyChangesAsync(deviceA, [CreateBookmark(WellKnownGuids.Toolbar, "Nodo conteso", "https://example.com", Guid.NewGuid())]);
        var nodeGuid = createResult.Acks[0].AssignedGuid!.Value;

        // Device A sposta correttamente il nodo in "other", sapendo che era sotto "toolbar".
        var moveA = await sync.ApplyChangesAsync(deviceA, [new NodeChangeDto
        {
            Operation = ChangeOperation.Move,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = nodeGuid,
            ParentGuid = WellKnownGuids.Other,
            ClientKnownParentGuid = WellKnownGuids.Toolbar
        }]);
        Assert.Equal(AckStatus.Moved, moveA.Acks[0].Status);

        // Device B, ignaro dello spostamento di A, prova a spostare lo stesso nodo in "mobile"
        // dichiarando ancora "toolbar" come parent conosciuto: è uno stato ormai stantio.
        var moveB = await sync.ApplyChangesAsync(deviceB, [new NodeChangeDto
        {
            Operation = ChangeOperation.Move,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = nodeGuid,
            ParentGuid = WellKnownGuids.Mobile,
            ClientKnownParentGuid = WellKnownGuids.Toolbar
        }]);

        Assert.Equal(AckStatus.MovedWithConflict, moveB.Acks[0].Status);

        var node = await db.Nodes.SingleAsync(n => n.Guid == nodeGuid);
        Assert.Equal(WellKnownGuids.Mobile, node.ParentGuid);

        var conflict = await db.ConflictLog.SingleAsync();
        Assert.Equal(nodeGuid, conflict.NodeGuid);
        Assert.Equal(WellKnownGuids.Other, conflict.CompetingParentGuidA);
        Assert.Equal(WellKnownGuids.Mobile, conflict.CompetingParentGuidB);
        Assert.Equal(WellKnownGuids.Mobile, conflict.WinningParentGuid);
    }

    [Fact]
    public async Task CartellaEliminataConFigliAggiuntiAltrove_VieneRipristinata()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, clock, sync) = await CreateSutAsync(factory);
        var deviceId = Guid.NewGuid();

        var folderResult = await sync.ApplyChangesAsync(deviceId, [new NodeChangeDto
        {
            Operation = ChangeOperation.Create,
            ClientChangeId = Guid.NewGuid(),
            ParentGuid = WellKnownGuids.Toolbar,
            NodeType = NodeType.Folder,
            Title = "Cartella condivisa"
        }]);
        var folderGuid = folderResult.Acks[0].AssignedGuid!.Value;

        await sync.ApplyChangesAsync(deviceId, [new NodeChangeDto { Operation = ChangeOperation.Delete, ClientChangeId = Guid.NewGuid(), NodeGuid = folderGuid }]);

        var folderAfterDelete = await db.Nodes.SingleAsync(n => n.Guid == folderGuid);
        Assert.True(folderAfterDelete.IsDeleted);

        // Un altro device, ignaro dell'eliminazione, aggiunge un nuovo figlio sotto la stessa cartella:
        // la cartella deve essere ripristinata automaticamente per non lasciare il figlio orfano.
        var childResult = await sync.ApplyChangesAsync(Guid.NewGuid(), [CreateBookmark(folderGuid, "Figlio che evita l'orfanità", "https://example.com", Guid.NewGuid())]);

        Assert.Equal(AckStatus.Created, childResult.Acks[0].Status);

        var folderAfterRestore = await db.Nodes.SingleAsync(n => n.Guid == folderGuid);
        Assert.False(folderAfterRestore.IsDeleted);
    }

    [Fact]
    public async Task Idempotenza_StessoClientChangeId_NonDuplicaLaModifica()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, clock, sync) = await CreateSutAsync(factory);
        var deviceId = Guid.NewGuid();
        var clientChangeId = Guid.NewGuid();

        var change = CreateBookmark(WellKnownGuids.Toolbar, "Unico", "https://example.com", clientChangeId);

        var first = await sync.ApplyChangesAsync(deviceId, [change]);
        var second = await sync.ApplyChangesAsync(deviceId, [change]);

        Assert.Equal(AckStatus.Created, first.Acks[0].Status);
        Assert.Equal(AckStatus.AlreadyApplied, second.Acks[0].Status);
        Assert.Equal(first.Acks[0].AssignedGuid, second.Acks[0].AssignedGuid);

        var count = await db.Nodes.CountAsync(n => n.Title == "Unico");
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task Move_DiUnSingoloNodo_NonGeneraUpdateACascataSuiFratelli()
    {
        using var factory = new SqliteInMemoryDbContextFactory();
        var (db, clock, sync) = await CreateSutAsync(factory);
        var deviceId = Guid.NewGuid();

        var nodeAResult = await sync.ApplyChangesAsync(deviceId, [CreateBookmark(WellKnownGuids.Toolbar, "Fratello A", "https://a.example.com", Guid.NewGuid())]);
        var nodeBResult = await sync.ApplyChangesAsync(deviceId, [CreateBookmark(WellKnownGuids.Toolbar, "Fratello B", "https://b.example.com", Guid.NewGuid())]);
        var nodeAGuid = nodeAResult.Acks[0].AssignedGuid!.Value;
        var nodeBGuid = nodeBResult.Acks[0].AssignedGuid!.Value;

        var changelogCountPrima = await db.ChangelogEntries.CountAsync();

        await sync.ApplyChangesAsync(deviceId, [new NodeChangeDto
        {
            Operation = ChangeOperation.Move,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = nodeAGuid,
            ParentGuid = WellKnownGuids.Other,
            ClientKnownParentGuid = WellKnownGuids.Toolbar
        }]);

        var changelogCountDopo = await db.ChangelogEntries.CountAsync();
        Assert.Equal(changelogCountPrima + 1, changelogCountDopo);

        var nodeB = await db.Nodes.SingleAsync(n => n.Guid == nodeBGuid);
        Assert.Equal(WellKnownGuids.Toolbar, nodeB.ParentGuid);
    }
}
