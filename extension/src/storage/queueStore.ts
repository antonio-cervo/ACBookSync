// Persistenza della coda di modifiche locali non ancora inviate al server.
// La logica di coalescing (Create+Update->Create, Create+Delete->niente, ecc.) vive
// separatamente in sync/queueReducer.ts (pura, testabile senza chrome.storage).
import browser from "webextension-polyfill";
import type { NodeChangeDto } from "../shared/types";
import { applyCandidateToQueue } from "../sync/queueReducer";
import { STORAGE_KEYS } from "./keys";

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

export async function setQueue(queue: PendingChange[]): Promise<void> {
  await browser.storage.local.set({ [STORAGE_KEYS.pendingQueue]: queue });
}

/** Rimuove dalla coda gli item il cui clientChangeId è stato confermato (ack) dal server. */
export async function removeFromQueue(clientChangeIds: readonly string[]): Promise<void> {
  const queue = await getQueue();
  const idsToRemove = new Set(clientChangeIds);
  const next = queue.filter((item) => !idsToRemove.has(item.change.clientChangeId ?? ""));
  await setQueue(next);
}

export async function clearQueue(): Promise<void> {
  await setQueue([]);
}

/** Applica il coalescing (queueReducer, puro) e persiste il risultato. */
export async function enqueueChange(nativeId: string, candidate: NodeChangeDto): Promise<void> {
  const queue = await getQueue();
  const next = applyCandidateToQueue(queue, nativeId, candidate);
  await setQueue(next);
}
