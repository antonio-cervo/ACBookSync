// Stato persistito del first-sync: rende l'operazione osservabile e ripristinabile anche
// se il service worker viene terminato a metà (MV3 lo permette). Non è ripredibile a metà
// (scelta deliberata, più semplice e sicura di un resume incrementale): se resta 'running'
// oltre la soglia, viene considerato fallito e va rilanciato da capo.
import browser from "webextension-polyfill";
import { STORAGE_KEYS } from "./keys";

export type FirstSyncChoice = "merge" | "overwrite-local" | "upload-local";
export type FirstSyncStatus = "idle" | "running" | "completed" | "failed";

export interface FirstSyncState {
  status: FirstSyncStatus;
  choice: FirstSyncChoice | null;
  startedAt: number | null;
  lastError: string | null;
}

const DEFAULT_STATE: FirstSyncState = { status: "idle", choice: null, startedAt: null, lastError: null };
const STALE_THRESHOLD_MS = 5 * 60 * 1000;

export async function getFirstSyncState(): Promise<FirstSyncState> {
  const stored = await browser.storage.local.get(STORAGE_KEYS.firstSyncState);
  const state = (stored[STORAGE_KEYS.firstSyncState] as FirstSyncState | undefined) ?? DEFAULT_STATE;

  if (state.status === "running" && state.startedAt !== null && Date.now() - state.startedAt >= STALE_THRESHOLD_MS) {
    return { ...state, status: "failed", lastError: "First-sync interrotto (service worker terminato a metà operazione): riprova" };
  }

  return state;
}

export async function setFirstSyncState(state: FirstSyncState): Promise<void> {
  await browser.storage.local.set({ [STORAGE_KEYS.firstSyncState]: state });
}
