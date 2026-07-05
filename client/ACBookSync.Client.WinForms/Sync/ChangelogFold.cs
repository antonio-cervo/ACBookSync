using ACBookSync.Core.Dtos;
using ACBookSync.Core.Enums;

namespace ACBookSync.Client.WinForms.Sync;

/// <summary>Stato "vivo" di un nodo in un dato momento, ricostruito dal changelog.</summary>
public record LiveNode(Guid Guid, Guid? ParentGuid, NodeType NodeType, string Title, string? Url, double Position);

/// <summary>
/// Porting di changelogFold.ts (estensione browser): ricostruisce lo stato vivo attuale a
/// partire da una sequenza di NodeChangeDto ottenuta da un pull completo (since=0). Ogni entry
/// è uno snapshot completo del nodo a quel momento (non un delta), quindi basta tenere l'ultima
/// entry incontrata per nodeGuid (la lista deve arrivare già ordinata per cursore crescente) e
/// scartare i tombstoned.
/// </summary>
public static class ChangelogFold
{
    public static Dictionary<Guid, LiveNode> FoldToSnapshot(IEnumerable<NodeChangeDto> changes)
    {
        var snapshot = new Dictionary<Guid, LiveNode>();

        foreach (var change in changes)
        {
            if (change.NodeGuid is not { } guid)
            {
                continue;
            }

            if (change.IsDeleted == true)
            {
                snapshot.Remove(guid);
                continue;
            }

            snapshot[guid] = new LiveNode(
                guid,
                change.ParentGuid,
                change.NodeType ?? NodeType.Bookmark,
                change.Title ?? "",
                change.Url,
                change.Position ?? 0);
        }

        return snapshot;
    }
}
