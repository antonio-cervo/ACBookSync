// Persistenza della coda di modifiche locali non ancora inviate al server.
// La logica di coalescing (Create+Update->Create, Create+Delete->niente, ecc.) vive
// separatamente in sync/queueReducer.ts (pura, testabile senza chrome.storage).
//
// Tutte le scritture passano da withStorageLock (vedi storageMutex.ts): la coda è un
// unico oggetto in storage e due scritture sovrapposte si cancellerebbero a vicenda.
import browser from "webextension-polyfill";
import type { NodeChangeDto } from "../shared/types";
import {
  applyCandidateToQueue,
  purgeRemovedSubtree,
  settleAcknowledged,
  type SettledChange,
} from "../sync/queueReducer";
import { STORAGE_KEYS } from "./keys";
import { withStorageLock } from "./storageMutex";

export interface PendingChange {
  /** Id nativo del browser per il nodo interessato: serve a ricollegare l'assignedGuid dopo l'ack di una Create. */
  nativeId: string;
  change: NodeChangeDto;
  enqueuedAt: number;
  attempts: number;
}

export async function getQueue(): Promise<PendingChange[]> {
  const stored = await browser.storage.local.get(STORAGE_KEYS.pendingQueue);
  return (stored[STORAGE_KEYS.pendingQueue] as PendingChange[] | undefined) ?? [];
}

async function writeQueue(queue: PendingChange[]): Promise<void> {
  await browser.storage.local.set({ [STORAGE_KEYS.pendingQueue]: queue });
}

function updateQueue(update: (queue: PendingChange[]) => PendingChange[]): Promise<void> {
  return withStorageLock(async () => {
    const queue = await getQueue();
    await writeQueue(update(queue));
  });
}

/** Toglie dalla coda le modifiche confermate dal server (vedi settleAcknowledged per i dettagli). */
export function settleQueue(settled: readonly SettledChange[]): Promise<void> {
  return updateQueue((queue) => settleAcknowledged(queue, settled, () => crypto.randomUUID()));
}

export function clearQueue(): Promise<void> {
  return updateQueue(() => []);
}

/** Applica il coalescing (queueReducer, puro) e persiste il risultato. */
export function enqueueChange(nativeId: string, candidate: NodeChangeDto): Promise<void> {
  return updateQueue((queue) => applyCandidateToQueue(queue, nativeId, candidate));
}

/** Dopo la cancellazione locale di un sottoalbero: toglie le modifiche pendenti che lo riguardano. */
export function purgeQueueForRemovedSubtree(removedNativeIds: ReadonlySet<string>, removedGuids: ReadonlySet<string>): Promise<void> {
  return updateQueue((queue) => purgeRemovedSubtree(queue, removedNativeIds, removedGuids));
}

/** True se in coda c'è una Create per questo nodo (nodo non ancora arrivato sul server). */
export async function hasPendingCreate(nativeId: string): Promise<boolean> {
  const queue = await getQueue();
  return queue.some((item) => item.nativeId === nativeId && item.change.operation === "Create");
}
