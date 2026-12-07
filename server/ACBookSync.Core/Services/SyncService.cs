using System.Text.Json;
using ACBookSync.Core.Abstractions;
using ACBookSync.Core.Data;
using ACBookSync.Core.Dtos;
using ACBookSync.Core.Entities;
using ACBookSync.Core.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACBookSync.Core.Services;

/// <summary>
/// Servizio centrale di sincronizzazione: applica le modifiche in arrivo dai device
/// (con risoluzione conflitti e idempotenza) e serve le pagine incrementali di pull.
/// </summary>
public class SyncService(AcBookSyncDbContext db, IConflictResolver conflictResolver, IClock clock, ILogger<SyncService> logger)
    : ISyncService
{
    private const int DefaultPullPageSize = 500;

    public async Task<SyncPullResponseDto> GetChangesSinceAsync(long since, int take, CancellationToken ct = default)
    {
        var pageSize = take <= 0 ? DefaultPullPageSize : Math.Min(take, DefaultPullPageSize);

        var entries = await db.ChangelogEntries
            .Where(c => c.Id > since)
            .OrderBy(c => c.Id)
            .Take(pageSize)
            .ToListAsync(ct);

        var changes = entries.Select(MapToChangeDto).ToList();
        var newCursor = entries.Count > 0 ? entries[^1].Id : since;

        logger.LogInformation("Pull sync: {Count} modifiche restituite, cursore {Cursor} -> {NewCursor}", changes.Count, since, newCursor);

        return new SyncPullResponseDto { NewCursor = newCursor, Changes = changes };
    }

    public async Task<SyncPushResponseDto> ApplyChangesAsync(Guid deviceId, IReadOnlyList<NodeChangeDto> changes, CancellationToken ct = default)
    {
        var acks = new List<NodeAckDto>();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        foreach (var change in changes)
        {
            var ack = await ApplySingleChangeAsync(deviceId, change, ct);
            acks.Add(ack);
        }

        var device = await db.Devices.FindAsync([deviceId], ct);
        if (device is not null)
        {
            device.LastSyncAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);

        var newCursor = await db.ChangelogEntries.Select(c => (long?)c.Id).MaxAsync(ct) ?? 0;

        logger.LogInformation("Push sync da device {DeviceId}: {Count} modifiche processate", deviceId, changes.Count);

        return new SyncPushResponseDto { NewCursor = newCursor, Acks = acks };
    }

    private async Task<NodeAckDto> ApplySingleChangeAsync(Guid deviceId, NodeChangeDto change, CancellationToken ct)
    {
        if (change.ClientChangeId is null)
        {
            return Reject(null, "ClientChangeId obbligatorio per ogni modifica");
        }

        var clientChangeId = change.ClientChangeId.Value;

        // Idempotenza: se questa esatta modifica (per questo device) è già stata applicata, non rifarla.
        var alreadyApplied = await db.ChangelogEntries
            .Where(c => c.DeviceOriginId == deviceId && c.ClientChangeId == clientChangeId)
            .Select(c => (Guid?)c.NodeGuid)
            .FirstOrDefaultAsync(ct);

        if (alreadyApplied is not null)
        {
            return new NodeAckDto
            {
                ClientChangeId = clientChangeId,
                Status = AckStatus.AlreadyApplied,
                AssignedGuid = alreadyApplied,
                ClientProvisionalId = change.ClientProvisionalId
            };
        }

        return change.Operation switch
        {
            ChangeOperation.Create => await ApplyCreateAsync(deviceId, change, ct),
            ChangeOperation.Update => await ApplyUpdateAsync(deviceId, change, ct),
            ChangeOperation.Move => await ApplyMoveAsync(deviceId, change, ct),
            ChangeOperation.Delete => await ApplyDeleteAsync(deviceId, change, ct),
            _ => Reject(clientChangeId, "Operazione non riconosciuta")
        };
    }

    private async Task<NodeAckDto> ApplyCreateAsync(Guid deviceId, NodeChangeDto change, CancellationToken ct)
    {
        var clientChangeId = change.ClientChangeId!.Value;

        // Il titolo può essere vuoto: i browser ammettono preferiti (tipicamente quelli nella
        // barra, con la sola icona) e cartelle senza nome. Rifiutarli li lasciava fuori dal
        // server e, lato estensione, senza mapping.
        if (change.ParentGuid is null || change.NodeType is null)
        {
            return Reject(clientChangeId, "ParentGuid e NodeType sono obbligatori per Create");
        }

        var parent = await db.Nodes.FindAsync([change.ParentGuid.Value], ct);
        if (parent is null)
        {
            return Reject(clientChangeId, "Parent non trovato");
        }

        var title = change.Title ?? string.Empty;
        var url = change.NodeType == NodeType.Bookmark ? change.Url : null;

        if (change.AdoptExistingExcept is not null && !parent.IsDeleted)
        {
            var excluded = change.AdoptExistingExcept;
            var existing = await db.Nodes
                .Where(n => n.ParentGuid == parent.Guid && !n.IsDeleted && n.NodeType == change.NodeType.Value
                            && n.Title == title && n.Url == url && !excluded.Contains(n.Guid))
                .OrderBy(n => n.Position)
                .FirstOrDefaultAsync(ct);

            if (existing is not null)
            {
                logger.LogInformation("Create da device {DeviceId}: adottato il nodo esistente {NodeGuid} invece di crearne un doppione", deviceId, existing.Guid);
                return new NodeAckDto
                {
                    ClientChangeId = clientChangeId,
                    Status = AckStatus.Adopted,
                    AssignedGuid = existing.Guid,
                    ClientProvisionalId = change.ClientProvisionalId
                };
            }
        }

        RestoreParentIfTombstoned(parent, deviceId);

        var now = clock.UtcNow;
        var position = change.Position ?? FractionalIndexService.GetPositionForAppend(await GetMaxPositionAsync(parent.Guid, ct));

        var node = new BookmarkNode
        {
            Guid = Guid.NewGuid(),
            ParentGuid = parent.Guid,
            NodeType = change.NodeType.Value,
            Title = title,
            Url = url,
            Position = position,
            DateAdded = now,
            LastModified = now,
            IsDeleted = false,
            DeviceOriginId = deviceId
        };

        db.Nodes.Add(node);
        WriteChangelog(node, ChangeOperation.Create, deviceId, clientChangeId);
        await db.SaveChangesAsync(ct);

        logger.LogDebug("Nodo creato {NodeGuid} sotto parent {ParentGuid} da device {DeviceId}", node.Guid, parent.Guid, deviceId);
        logger.LogDebug("Create dettagli: Title={Title} Url={Url}", node.Title, node.Url);

        return new NodeAckDto
        {
            ClientChangeId = clientChangeId,
            Status = AckStatus.Created,
            AssignedGuid = node.Guid,
            ClientProvisionalId = change.ClientProvisionalId
        };
    }

    private async Task<NodeAckDto> ApplyUpdateAsync(Guid deviceId, NodeChangeDto change, CancellationToken ct)
    {
        var clientChangeId = change.ClientChangeId!.Value;

        if (change.NodeGuid is null)
        {
            return Reject(clientChangeId, "NodeGuid obbligatorio per Update");
        }

        var node = await db.Nodes.FindAsync([change.NodeGuid.Value], ct);
        if (node is null)
        {
            return Reject(clientChangeId, "Nodo non trovato");
        }

        // Conflitto update-vs-delete: la modifica vince sempre, il nodo viene resuscitato.
        var wasRestored = conflictResolver.IsUpdateOnDeletedNode(node);
        if (wasRestored)
        {
            node.IsDeleted = false;
            node.DeletedAt = null;
        }

        if (change.Title is not null)
        {
            node.Title = change.Title;
        }

        if (change.Url is not null && node.NodeType == NodeType.Bookmark)
        {
            node.Url = change.Url;
        }

        node.LastModified = clock.UtcNow;

        WriteChangelog(node, ChangeOperation.Update, deviceId, clientChangeId);
        await db.SaveChangesAsync(ct);

        logger.LogDebug("Nodo aggiornato {NodeGuid} da device {DeviceId} (restore={Restored})", node.Guid, deviceId, wasRestored);

        return new NodeAckDto
        {
            ClientChangeId = clientChangeId,
            Status = wasRestored ? AckStatus.UpdatedAndRestored : AckStatus.Updated
        };
    }

    private async Task<NodeAckDto> ApplyMoveAsync(Guid deviceId, NodeChangeDto change, CancellationToken ct)
    {
        var clientChangeId = change.ClientChangeId!.Value;

        if (change.NodeGuid is null || change.ParentGuid is null)
        {
            return Reject(clientChangeId, "NodeGuid e ParentGuid (nuovo) sono obbligatori per Move");
        }

        var node = await db.Nodes.FindAsync([change.NodeGuid.Value], ct);
        if (node is null)
        {
            return Reject(clientChangeId, "Nodo non trovato");
        }

        if (node.ParentGuid is null)
        {
            return Reject(clientChangeId, "Non è possibile spostare una cartella radice");
        }

        var newParent = await db.Nodes.FindAsync([change.ParentGuid.Value], ct);
        if (newParent is null)
        {
            return Reject(clientChangeId, "Nuovo parent non trovato");
        }

        RestoreParentIfTombstoned(newParent, deviceId);

        // Un client che sposta un nodo lo ha ancora: se nel frattempo era stato cancellato
        // (tipicamente dalla cancellazione a cascata della cartella in cui si trovava prima),
        // lo si ripristina invece di spostare un nodo morto, che resterebbe perso.
        var wasRestored = node.IsDeleted;
        if (wasRestored)
        {
            node.IsDeleted = false;
            node.DeletedAt = null;
        }

        var actualCurrentParent = node.ParentGuid.Value;
        var clientKnownParent = change.ClientKnownParentGuid ?? actualCurrentParent;
        var evaluation = conflictResolver.EvaluateMove(actualCurrentParent, clientKnownParent, newParent.Guid);

        if (evaluation.HasConflict)
        {
            db.ConflictLog.Add(new ConflictLogEntry
            {
                NodeGuid = node.Guid,
                CompetingParentGuidA = evaluation.CompetingParentGuidA,
                CompetingParentGuidB = evaluation.CompetingParentGuidB,
                WinningParentGuid = evaluation.WinningParentGuid,
                ConflictType = ConflictType.MoveConflict,
                DetectedAt = clock.UtcNow
            });

            logger.LogInformation(
                "Conflitto di move rilevato su nodo {NodeGuid}: parent atteso dal client {ClientKnown}, parent effettivo {Actual}, vince {Winning}",
                node.Guid, clientKnownParent, actualCurrentParent, evaluation.WinningParentGuid);
        }

        node.ParentGuid = newParent.Guid;
        node.Position = change.Position ?? FractionalIndexService.GetPositionForAppend(await GetMaxPositionAsync(newParent.Guid, ct));
        node.LastModified = clock.UtcNow;

        WriteChangelog(node, ChangeOperation.Move, deviceId, clientChangeId);
        await db.SaveChangesAsync(ct);

        if (wasRestored)
        {
            logger.LogInformation("Nodo {NodeGuid} cancellato ripristinato da un Move del device {DeviceId}", node.Guid, deviceId);
        }

        return new NodeAckDto
        {
            ClientChangeId = clientChangeId,
            Status = evaluation.HasConflict ? AckStatus.MovedWithConflict : AckStatus.Moved
        };
    }

    private async Task<NodeAckDto> ApplyDeleteAsync(Guid deviceId, NodeChangeDto change, CancellationToken ct)
    {
        var clientChangeId = change.ClientChangeId!.Value;

        if (change.NodeGuid is null)
        {
            return Reject(clientChangeId, "NodeGuid obbligatorio per Delete");
        }

        var node = await db.Nodes.FindAsync([change.NodeGuid.Value], ct);
        if (node is null)
        {
            // Nodo già assente: operazione idempotente, nessun errore.
            return new NodeAckDto { ClientChangeId = clientChangeId, Status = AckStatus.Deleted };
        }

        var now = clock.UtcNow;
        node.IsDeleted = true;
        node.DeletedAt = now;
        node.LastModified = now;

        WriteChangelog(node, ChangeOperation.Delete, deviceId, clientChangeId);

        if (node.NodeType == NodeType.Folder)
        {
            if (change.KnownDescendantGuids is null)
            {
                await CascadeTombstoneChildrenAsync(node.Guid, deviceId, now, ct);
            }
            else
            {
                await CascadeTombstoneKnownChildrenAsync(node, change.KnownDescendantGuids.ToHashSet(), deviceId, now, ct);
            }
        }

        await db.SaveChangesAsync(ct);

        logger.LogDebug("Nodo eliminato (tombstone) {NodeGuid} da device {DeviceId}", node.Guid, deviceId);

        return new NodeAckDto { ClientChangeId = clientChangeId, Status = AckStatus.Deleted };
    }

    /// <summary>
    /// Propaga il tombstone ai figli non ancora eliminati di una cartella eliminata, così non
    /// restano "vivi" sotto un parent morto. Le entry di changelog generate non hanno ClientChangeId
    /// proprio (sono derivate, non richieste esplicitamente dal client).
    /// </summary>
    private async Task CascadeTombstoneChildrenAsync(Guid parentGuid, Guid deviceId, DateTimeOffset now, CancellationToken ct)
    {
        var children = await db.Nodes.Where(n => n.ParentGuid == parentGuid && !n.IsDeleted).ToListAsync(ct);

        foreach (var child in children)
        {
            child.IsDeleted = true;
            child.DeletedAt = now;
            child.LastModified = now;
            WriteChangelog(child, ChangeOperation.Delete, deviceId, null);

            if (child.NodeType == NodeType.Folder)
            {
                await CascadeTombstoneChildrenAsync(child.Guid, deviceId, now, ct);
            }
        }
    }

    /// <summary>
    /// Cancellazione a cascata prudente: si cancellano solo i discendenti che il client
    /// sapeva essere nella cartella (<paramref name="known"/>). Gli altri figli vivi
    /// (aggiunti da un altro device e non ancora visti dal client, o arrivati lì per uno
    /// spostamento che il client non ha mai inviato) vengono spostati in fondo al parent
    /// della cartella cancellata, così non spariscono da tutti i browser per una
    /// cancellazione che non li riguardava.
    /// </summary>
    private async Task CascadeTombstoneKnownChildrenAsync(BookmarkNode deletedFolder, HashSet<Guid> known, Guid deviceId, DateTimeOffset now, CancellationToken ct)
    {
        var rescueParentGuid = deletedFolder.ParentGuid;
        var pending = new Queue<Guid>();
        pending.Enqueue(deletedFolder.Guid);

        while (pending.Count > 0)
        {
            var parentGuid = pending.Dequeue();
            var children = await db.Nodes.Where(n => n.ParentGuid == parentGuid && !n.IsDeleted).ToListAsync(ct);

            foreach (var child in children)
            {
                if (known.Contains(child.Guid))
                {
                    child.IsDeleted = true;
                    child.DeletedAt = now;
                    child.LastModified = now;
                    WriteChangelog(child, ChangeOperation.Delete, deviceId, null);

                    if (child.NodeType == NodeType.Folder)
                    {
                        pending.Enqueue(child.Guid);
                    }
                }
                else if (rescueParentGuid is { } rescueGuid)
                {
                    await db.SaveChangesAsync(ct);
                    child.ParentGuid = rescueGuid;
                    child.Position = FractionalIndexService.GetPositionForAppend(await GetMaxPositionAsync(rescueGuid, ct));
                    child.LastModified = now;
                    WriteChangelog(child, ChangeOperation.Move, deviceId, null);

                    logger.LogWarning(
                        "Cancellazione della cartella {FolderGuid}: il nodo {NodeGuid} non era noto al client, spostato in {RescueGuid} invece di cancellarlo",
                        deletedFolder.Guid, child.Guid, rescueGuid);
                }
            }
        }
    }

    /// <summary>
    /// Ripristina un nodo genitore tombstoned prima di agganciarvi un Create o un Move,
    /// così i figli non diventano orfani sotto una cartella morta.
    /// </summary>
    private void RestoreParentIfTombstoned(BookmarkNode parent, Guid deviceId)
    {
        if (!conflictResolver.ParentIsTombstoned(parent))
        {
            return;
        }

        parent.IsDeleted = false;
        parent.DeletedAt = null;
        parent.LastModified = clock.UtcNow;
        WriteChangelog(parent, ChangeOperation.Update, deviceId, null);

        logger.LogDebug("Cartella {ParentGuid} ripristinata automaticamente per evitare figli orfani", parent.Guid);
    }

    private async Task<double?> GetMaxPositionAsync(Guid parentGuid, CancellationToken ct)
    {
        return await db.Nodes
            .Where(n => n.ParentGuid == parentGuid && !n.IsDeleted)
            .Select(n => (double?)n.Position)
            .MaxAsync(ct);
    }

    private void WriteChangelog(BookmarkNode node, ChangeOperation operation, Guid deviceId, Guid? clientChangeId)
    {
        var snapshot = new NodeSnapshotPayload(node.ParentGuid, node.NodeType, node.Title, node.Url, node.Position, node.IsDeleted);

        db.ChangelogEntries.Add(new ChangelogEntry
        {
            NodeGuid = node.Guid,
            Operation = operation,
            ServerTimestamp = clock.UtcNow,
            DeviceOriginId = deviceId,
            ClientChangeId = clientChangeId,
            PayloadSnapshot = JsonSerializer.Serialize(snapshot)
        });
    }

    private static NodeAckDto Reject(Guid? clientChangeId, string reason) => new()
    {
        ClientChangeId = clientChangeId,
        Status = AckStatus.Rejected,
        RejectReason = reason
    };

    private static NodeChangeDto MapToChangeDto(ChangelogEntry entry)
    {
        var snapshot = JsonSerializer.Deserialize<NodeSnapshotPayload>(entry.PayloadSnapshot)
                       ?? throw new InvalidOperationException($"Snapshot non deserializzabile per changelog {entry.Id}");

        return new NodeChangeDto
        {
            Operation = entry.Operation,
            ClientChangeId = entry.ClientChangeId,
            NodeGuid = entry.NodeGuid,
            ParentGuid = snapshot.ParentGuid,
            NodeType = snapshot.NodeType,
            Title = snapshot.Title,
            Url = snapshot.Url,
            Position = snapshot.Position,
            IsDeleted = snapshot.IsDeleted
        };
    }
}
