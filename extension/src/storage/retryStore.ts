// Eventi locali non ancora traducibili in una modifica per il server, persistiti in
// chrome.storage.local: prima vivevano solo in memoria e sparivano quando Chrome fermava
// il service worker (circa 30 secondi di inattività), lasciando il server indietro senza
// alcun avviso.
//
// Ogni entry dice solo "questo nodo va creato" o "questo nodo va spostato": i dati veri
// (parent, titolo, url, posizione) si rileggono dall'albero nativo al momento del
// tentativo, così un nodo spostato o rinominato nel frattempo viene inviato com'è adesso.
import browser from "webextension-polyfill";
import { STORAGE_KEYS } from "./keys";
import { withStorageLock } from "./storageMutex";

export interface RetryEntry {
  nativeId: string;
  /** create: nodo che il server non conosce. move: nodo noto, spostato in una cartella non ancora mappata. */
  kind: "create" | "move";
  attempts: number;
  firstSeenAt: number;
  /** True se il nodo è stato trovato dalla riconciliazione: la Create chiede al server di adottare un nodo uguale già esistente. */
  adopt?: boolean;
}

/** Nodi la cui Create è stata rifiutata dal server: nativeId -> momento del rifiuto. */
export type RejectedCreates = Record<string, number>;

export async function getRetryQueue(): Promise<RetryEntry[]> {
  const stored = await browser.storage.local.get(STORAGE_KEYS.retryQueue);
  return (stored[STORAGE_KEYS.retryQueue] as RetryEntry[] | undefined) ?? [];
}

export function updateRetryQueue(update: (queue: RetryEntry[]) => RetryEntry[]): Promise<void> {
  return withStorageLock(async () => {
    const queue = await getRetryQueue();
    await browser.storage.local.set({ [STORAGE_KEYS.retryQueue]: update(queue) });
  });
}

/** Aggiunge nodi alla retry queue; per un nodo già presente, una "create" prevale su una "move". */
export function addRetries(
  nativeIds: readonly string[],
  kind: RetryEntry["kind"],
  options: { adopt?: boolean; now?: number } = {},
): Promise<void> {
  const now = options.now ?? Date.now();
  return updateRetryQueue((queue) => {
    let next = [...queue];
    for (const nativeId of nativeIds) {
      const existing = next.find((entry) => entry.nativeId === nativeId);
      if (!existing) {
        const entry: RetryEntry = { nativeId, kind, attempts: 0, firstSeenAt: now };
        if (options.adopt) {
          entry.adopt = true;
        }
        next.push(entry);
      } else if (existing.kind === "move" && kind === "create") {
        next = next.map((entry) => (entry.nativeId === nativeId ? { ...entry, kind } : entry));
      }
    }
    return next;
  });
}

export function addRetry(nativeId: string, kind: RetryEntry["kind"]): Promise<void> {
  return addRetries([nativeId], kind);
}

export function removeRetries(nativeIds: ReadonlySet<string>): Promise<void> {
  return updateRetryQueue((queue) => queue.filter((entry) => !nativeIds.has(entry.nativeId)));
}

export async function getRejectedCreates(): Promise<RejectedCreates> {
  const stored = await browser.storage.local.get(STORAGE_KEYS.rejectedCreates);
  return (stored[STORAGE_KEYS.rejectedCreates] as RejectedCreates | undefined) ?? {};
}

export function recordRejectedCreate(nativeId: string, now: number = Date.now()): Promise<void> {
  return withStorageLock(async () => {
    const rejected = await getRejectedCreates();
    rejected[nativeId] = now;
    await browser.storage.local.set({ [STORAGE_KEYS.rejectedCreates]: rejected });
  });
}
