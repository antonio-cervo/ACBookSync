// Logica PURA: ricostruisce lo stato "vivo" attuale a partire da una sequenza di
// NodeChangeDto ricevuti in pull. Ogni entry è uno snapshot completo del nodo a quel
// momento (non un delta), quindi basta tenere l'ultima entry incontrata per nodeGuid
// (l'array deve arrivare già ordinato per cursore crescente) e scartare i tombstoned.
import type { NodeChangeDto, NodeType } from "../shared/types";

export interface LiveNode {
  guid: string;
  parentGuid: string | null;
  nodeType: NodeType;
  title: string;
  url: string | null;
  position: number;
}

export function foldChangelogToSnapshot(changes: readonly NodeChangeDto[]): Map<string, LiveNode> {
  const snapshot = new Map<string, LiveNode>();

  for (const change of changes) {
    if (!change.nodeGuid) {
      continue;
    }

    if (change.isDeleted) {
      snapshot.delete(change.nodeGuid);
      continue;
    }

    snapshot.set(change.nodeGuid, {
      guid: change.nodeGuid,
      parentGuid: change.parentGuid,
      nodeType: change.nodeType ?? "Bookmark",
      title: change.title ?? "",
      url: change.url ?? null,
      position: change.position ?? 0,
    });
  }

  return snapshot;
}
