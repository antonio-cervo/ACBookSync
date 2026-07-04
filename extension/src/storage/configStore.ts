// Configurazione utente persistita: URL server, token, nome dispositivo, intervallo di polling,
// stato del first-sync e dell'ultimo sync. Vive in chrome.storage.local, mai solo in memoria
// (il service worker MV3 viene terminato e riavviato spesso).
import browser from "webextension-polyfill";
import { STORAGE_KEYS } from "./keys";

export type LastSyncOutcome = "never" | "success" | "error";

export interface LastSyncInfo {
  timestamp: number | null;
  outcome: LastSyncOutcome;
  errorMessage: string | null;
}

export interface ConfigState {
  serverUrl: string | null;
  token: string | null;
  /** Solo etichetta locale per la UI: non viene mai inviata al server. */
  deviceName: string;
  pollIntervalMinutes: number;
  firstSyncCompleted: boolean;
  consecutiveFailures: number;
  lastSync: LastSyncInfo;
}

export const DEFAULT_CONFIG: ConfigState = {
  serverUrl: null,
  token: null,
  deviceName: "",
  pollIntervalMinutes: 5,
  firstSyncCompleted: false,
  consecutiveFailures: 0,
  lastSync: { timestamp: null, outcome: "never", errorMessage: null },
};

export async function getConfig(): Promise<ConfigState> {
  const stored = await browser.storage.local.get(STORAGE_KEYS.config);
  const value = stored[STORAGE_KEYS.config] as ConfigState | undefined;
  return value ? { ...DEFAULT_CONFIG, ...value } : { ...DEFAULT_CONFIG };
}

export async function updateConfig(patch: Partial<ConfigState>): Promise<ConfigState> {
  const current = await getConfig();
  const next: ConfigState = { ...current, ...patch };
  await browser.storage.local.set({ [STORAGE_KEYS.config]: next });
  return next;
}
