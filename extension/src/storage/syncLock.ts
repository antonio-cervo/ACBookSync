// Lock di sincronizzazione: evita cicli sovrapposti tra alarm periodico, debounce degli
// eventi locali e pulsante "Sync ora". Un lock rimasto 'running' oltre la soglia viene
// considerato uno stallo (service worker terminato a metà del ciclo precedente) e sbloccato.
import browser from "webextension-polyfill";
import { STORAGE_KEYS } from "./keys";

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
 * Nota: non è atomico a livello di storage (get+set separati), quindi in teoria due
 * trigger quasi simultanei potrebbero entrambi acquisirlo; le operazioni di sync sono
 * comunque idempotenti (clientChangeId lato server, overwrite per nativeId lato mapping),
 * quindi il caso raro è tollerabile e non corrompe lo stato.
 */
export async function tryAcquireSyncLock(now: number = Date.now()): Promise<boolean> {
  const current = await getLockState();
  const isStale = current.startedAt !== null && now - current.startedAt >= STALE_THRESHOLD_MS;

  if (current.owner === "running" && !isStale) {
    return false;
  }

  await setLockState({ owner: "running", startedAt: now });
  return true;
}

export async function releaseSyncLock(): Promise<void> {
  await setLockState({ owner: "idle", startedAt: null });
}
