// Lock di sincronizzazione: evita cicli sovrapposti tra alarm periodico, debounce degli
// eventi locali e pulsante "Sync ora". Un lock rimasto 'running' oltre la soglia viene
// considerato uno stallo (service worker terminato a metà del ciclo precedente) e sbloccato.
import browser from "webextension-polyfill";
import { STORAGE_KEYS } from "./keys";
import { withStorageLock } from "./storageMutex";

export interface SyncLockState {
  owner: "idle" | "running";
  startedAt: number | null;
}

const STALE_THRESHOLD_MS = 2 * 60 * 1000;

async function getLockState(): Promise<SyncLockState> {
  const stored = await browser.storage.local.get(STORAGE_KEYS.syncLock);
  return (stored[STORAGE_KEYS.syncLock] as SyncLockState | undefined) ?? { owner: "idle", startedAt: null };
}

async function setLockState(state: SyncLockState): Promise<void> {
  await browser.storage.local.set({ [STORAGE_KEYS.syncLock]: state });
}

/**
 * Prova ad acquisire il lock. Ritorna false se un ciclo è già effettivamente in corso.
 * Lettura e scrittura avvengono dentro la fila unica dello storage (storageMutex), quindi
 * due trigger quasi simultanei nello stesso service worker non possono acquisirlo entrambi.
 */
export function tryAcquireSyncLock(now: number = Date.now()): Promise<boolean> {
  return withStorageLock(async () => {
    const current = await getLockState();
    const isStale = current.startedAt !== null && now - current.startedAt >= STALE_THRESHOLD_MS;

    if (current.owner === "running" && !isStale) {
      return false;
    }

    await setLockState({ owner: "running", startedAt: now });
    return true;
  });
}

export function releaseSyncLock(): Promise<void> {
  return withStorageLock(() => setLockState({ owner: "idle", startedAt: null }));
}
