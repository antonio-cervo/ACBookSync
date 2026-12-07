// Invio di POST /api/sync/changes e applicazione dei NodeAckDto ricevuti: aggiorna la
// mapping locale (in particolare l'assignedGuid per le Create) e rimuove dalla coda le
// modifiche confermate. Se il fetch fallisce a livello di rete, la coda NON viene toccata:
// verrà reinviata al prossimo ciclo con gli stessi clientChangeId (idempotente lato server).
import { pushChanges } from "../shared/apiClient";
import { logger } from "../shared/logger";
import type { NodeAckDto } from "../shared/types";
import { advanceCursor } from "../storage/cursorStore";
import { patchMapping, setMapping, type MappingEntry } from "../storage/mappingStore";
import { getQueue, settleQueue, type PendingChange } from "../storage/queueStore";
import { recordRejectedCreate } from "../storage/retryStore";
import type { SettledChange } from "./queueReducer";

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

    const settled: SettledChange[] = [];

    for (let i = 0; i < response.acks.length; i++) {
      const ack = response.acks[i];
      const item = batch[i];
      if (!ack || !item) {
        continue;
      }

      await applyAckSideEffects(item, ack);

      if (ack.clientChangeId) {
        settled.push({ sent: item, assignedGuid: ack.assignedGuid });
      }
    }

    if (settled.length > 0) {
      await settleQueue(settled);
    }

    await advanceCursor(response.newCursor);
  }
}

async function applyAckSideEffects(item: PendingChange, ack: NodeAckDto): Promise<void> {
  if (ack.status === "Rejected") {
    logger.warn(`Modifica rifiutata dal server (nativeId ${item.nativeId}): ${ack.rejectReason ?? "motivo sconosciuto"}`);
    if (item.change.operation === "Create") {
      // Il nodo resta non mappato: la riconciliazione non lo ripropone per un giorno.
      await recordRejectedCreate(item.nativeId);
    }
    return;
  }

  // Gli effetti sulla mapping dipendono dall'operazione inviata, non dallo stato dell'ack:
  // un AlreadyApplied (reinvio dopo un errore di rete) può riguardare qualsiasi operazione,
  // e trattarlo sempre come una Create riscriveva la entry di un Move/Update con tipo e
  // titolo sbagliati.
  const change = item.change;
  switch (change.operation) {
    case "Create": {
      if (!ack.assignedGuid) {
        return;
      }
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
    case "Update": {
      const patch: Partial<MappingEntry> = {};
      if (change.title !== null) {
        patch.lastKnownTitle = change.title;
      }
      if (change.url !== null) {
        patch.lastKnownUrl = change.url;
      }
      await patchMapping(item.nativeId, patch);
      return;
    }
    case "Move": {
      const patch: Partial<MappingEntry> = { lastKnownParentGuid: change.parentGuid };
      if (change.position !== null) {
        patch.lastKnownPosition = change.position;
      }
      await patchMapping(item.nativeId, patch);
      return;
    }
    case "Delete":
      // La mapping del nodo è già stata ripulita al momento della cattura dell'evento locale.
      return;
  }
}
