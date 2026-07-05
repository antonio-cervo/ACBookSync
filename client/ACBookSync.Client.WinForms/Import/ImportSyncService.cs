using ACBookSync.Client.WinForms.Api;
using ACBookSync.Client.WinForms.Sync;
using ACBookSync.Core.Dtos;
using ACBookSync.Core.Enums;
using ACBookSync.Core.Services;

namespace ACBookSync.Client.WinForms.Import;

/// <summary>
/// Porting di dedupMatcher.ts + mergeChildren/uploadChildren (extension/src/firstSync) per portare
/// l'area di lavoro importata sul server. A differenza dell'estensione (che mergia un profilo
/// browser locale in entrambe le direzioni), qui l'operazione è sempre unidirezionale
/// (staged -> server): un nodo presente solo sul server non viene mai "riportato" nell'area di
/// lavoro, resta semplicemente invariato.
/// </summary>
public static class ImportSyncService
{
    /// <summary>Carica solo ciò che non esiste già (per titolo+url) sotto la stessa radice canonica, ricorsivamente per le cartelle.</summary>
    public static async Task MergeIntoServerAsync(
        AcBookSyncApiClient client,
        Guid canonicalRootGuid,
        IReadOnlyList<StagedNode> stagedChildren,
        CancellationToken ct = default)
    {
        var snapshot = ChangelogFold.FoldToSnapshot(await client.PullAllChangesAsync(ct));
        await MergeChildrenAsync(client, canonicalRootGuid, stagedChildren, snapshot, ct);
    }

    /// <summary>
    /// Elimina tutti i figli diretti attuali della radice (il server propaga il cascade tombstone
    /// sui loro discendenti) e ricrea da zero l'intero sottoalbero importato. Distruttivo e
    /// irreversibile dall'interfaccia utente: il chiamante deve aver già ottenuto conferma esplicita.
    /// </summary>
    public static async Task ReplaceRootAsync(
        AcBookSyncApiClient client,
        Guid canonicalRootGuid,
        IReadOnlyList<StagedNode> stagedChildren,
        CancellationToken ct = default)
    {
        var snapshot = ChangelogFold.FoldToSnapshot(await client.PullAllChangesAsync(ct));
        var currentChildren = snapshot.Values.Where(n => n.ParentGuid == canonicalRootGuid).ToList();

        if (currentChildren.Count > 0)
        {
            var deletes = currentChildren
                .Select(n => new NodeChangeDto
                {
                    Operation = ChangeOperation.Delete,
                    ClientChangeId = Guid.NewGuid(),
                    NodeGuid = n.Guid,
                })
                .ToList();

            await client.PushChangesAsync(deletes, ct);
        }

        await CreateSubtreeAsync(client, canonicalRootGuid, stagedChildren, ct);
    }

    private static async Task MergeChildrenAsync(
        AcBookSyncApiClient client,
        Guid serverParentGuid,
        IReadOnlyList<StagedNode> stagedChildren,
        IReadOnlyDictionary<Guid, LiveNode> snapshot,
        CancellationToken ct)
    {
        var serverSiblings = snapshot.Values.Where(n => n.ParentGuid == serverParentGuid).ToList();
        var toCreate = new List<StagedNode>();

        foreach (var staged in stagedChildren)
        {
            if (staged.IsFolder)
            {
                var match = MatchFolder(staged, serverSiblings);
                if (match is not null)
                {
                    await MergeChildrenAsync(client, match.Guid, staged.Children, snapshot, ct);
                    continue;
                }
            }
            else
            {
                if (MatchBookmark(staged, serverSiblings) is not null)
                {
                    continue; // già presente, nulla da fare
                }
            }

            toCreate.Add(staged);
        }

        if (toCreate.Count > 0)
        {
            await CreateSubtreeAsync(client, serverParentGuid, toCreate, ct);
        }
    }

    /// <summary>PURA, porting di dedupMatcher.matchBookmark: stesso url E stesso titolo nella stessa cartella = duplicato.</summary>
    public static LiveNode? MatchBookmark(StagedNode staged, IReadOnlyList<LiveNode> serverSiblings) =>
        serverSiblings.FirstOrDefault(c => c.NodeType == NodeType.Bookmark && c.Url == staged.Url && c.Title == staged.Title);

    /// <summary>PURA, porting di dedupMatcher.matchFolder: stesso titolo nella stessa cartella padre = stessa cartella.</summary>
    public static LiveNode? MatchFolder(StagedNode staged, IReadOnlyList<LiveNode> serverSiblings) =>
        serverSiblings.FirstOrDefault(c => c.NodeType == NodeType.Folder && c.Title == staged.Title);

    /// <summary>Un batch di Create per livello (non uno per nodo), ricorsivo sui figli usando il guid assegnato dal server.</summary>
    private static async Task CreateSubtreeAsync(
        AcBookSyncApiClient client,
        Guid parentGuid,
        IReadOnlyList<StagedNode> nodes,
        CancellationToken ct)
    {
        if (nodes.Count == 0)
        {
            return;
        }

        double position = 0;
        var changes = nodes
            .Select(n =>
            {
                position += FractionalIndexService.DefaultGap;
                return new NodeChangeDto
                {
                    Operation = ChangeOperation.Create,
                    ClientChangeId = Guid.NewGuid(),
                    ParentGuid = parentGuid,
                    NodeType = n.IsFolder ? NodeType.Folder : NodeType.Bookmark,
                    Title = n.Title,
                    Url = n.Url,
                    Position = position,
                };
            })
            .ToList();

        var response = await client.PushChangesAsync(changes, ct);

        for (var i = 0; i < response.Acks.Count; i++)
        {
            var ack = response.Acks[i];
            var node = nodes[i];

            if (ack.Status == AckStatus.Rejected || ack.AssignedGuid is not { } assignedGuid)
            {
                continue;
            }

            if (node.IsFolder && node.Children.Count > 0)
            {
                await CreateSubtreeAsync(client, assignedGuid, node.Children, ct);
            }
        }
    }
}
