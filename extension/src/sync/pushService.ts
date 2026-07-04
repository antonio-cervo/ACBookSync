// Invio di POST /api/sync/changes e applicazione dei NodeAckDto ricevuti: aggiorna la
// mapping locale (in particolare l'assignedGuid per le Create) e rimuove dalla coda le
// modifiche confermate. Se il fetch fallisce a livello di rete, la coda NON viene toccata:
// verrà reinviata al prossimo ciclo con gli stessi clientChangeId (idempotente lato server).
import { pushChanges } from "../shared/apiClient";
import { logger } from "../shared/logger";
import type { NodeAckDto } from "../shared/types";
import { advanceCursor } from "../storage/cursorStore";
import { getMappingByNativeId, setMapping, type MappingEntry } from "../storage/mappingStore";
import { getQueue, removeFromQueue, type PendingChange } from "../storage/queueStore";

const CHUNK_SIZE = 200;

function chunk<T>(items: readonly T[], size: number): T[][] {
  const chunks: T[][] = [];
  for (let i = 0; i < items.length; i += size) {
    chunks.push(items.slice(i, i + size));
  }
  return chunks;
}

export async function flushQueue(serverUrl: string, token: string): Promise<void> {
  const queue = await getQueue();
  if (queue.length === 0) {
    return;
  }

  for (const batch of chunk(queue, CHUNK_SIZE)) {
    const response = await pushChanges(
      serverUrl,
      token,
      batch.map((item) => item.change),
    );

    const acknowledgedIds: string[] = [];

    for (let i = 0; i < response.acks.length; i++) {
      const ack = response.acks[i];
      const item = batch[i];
      if (!ack || !item) {
        continue;
      }

      await applyAckSideEffects(item, ack);

      if (ack.clientChangeId) {
        acknowledgedIds.push(ack.clientChangeId);
      }
    }

    if (acknowledgedIds.length > 0) {
      await removeFromQueue(acknowledgedIds);
    }

    await advanceCursor(response.newCursor);
  }
}

async function applyAckSideEffects(item: PendingChange, ack: NodeAckDto): Promise<void> {
  switch (ack.status) {
    case "Created":
    case "AlreadyApplied": {
      if (!ack.assignedGuid) {
        return;
      }
      const change = item.change;
      const entry: MappingEntry = {
        guid: ack.assignedGuid,
        nodeType: change.nodeType ?? "Bookmark",
        isRoot: false,
        lastKnownParentGuid: change.parentGuid,
        lastKnownPosition: change.position ?? 0,
        lastKnownTitle: change.title ?? "",
        lastKnownUrl: change.url ?? null,
      };
      await setMapping(item.nativeId, entry);
      return;
    }
    case "Updated":
    case "UpdatedAndRestored": {
      const entry = await getMappingByNativeId(item.nativeId);
      if (entry) {
        await setMapping(item.nativeId, {
          ...entry,
          lastKnownTitle: item.change.title ?? entry.lastKnownTitle,
          lastKnownUrl: item.change.url ?? entry.lastKnownUrl,
        });
      }
      return;
    }
    case "Moved":
    case "MovedWithConflict": {
      const entry = await getMappingByNativeId(item.nativeId);
      if (entry) {
        await setMapping(item.nativeId, {
          ...entry,
          lastKnownParentGuid: item.change.parentGuid,
          lastKnownPosition: item.change.position ?? entry.lastKnownPosition,
        });
      }
      return;
    }
    case "Deleted":
      // La mapping del nodo è già stata ripulita al momento della cattura dell'evento locale.
      return;
    case "Rejected":
      logger.warn(`Modifica rifiutata dal server (nativeId ${item.nativeId}): ${ack.rejectReason ?? "motivo sconosciuto"}`);
      return;
  }
}
