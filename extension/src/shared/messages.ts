// Messaggi scambiati tra la pagina opzioni e il service worker di background.
// Il lavoro vero (sync, first-sync) gira sempre nel background: la pagina opzioni si
// limita a inviare il messaggio e può chiudersi senza interrompere nulla.
import type { FirstSyncChoice } from "../storage/firstSyncStateStore";

export type ExtensionMessage =
  | { type: "RUN_SYNC_NOW" }
  | { type: "START_FIRST_SYNC"; choice: FirstSyncChoice }
  | { type: "TEST_CONNECTION"; serverUrl: string; token: string };
