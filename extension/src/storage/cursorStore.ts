// Cursore di sincronizzazione: ultima posizione confermata nel changelog del server.
import browser from "webextension-polyfill";
import { STORAGE_KEYS } from "./keys";

export async function getCursor(): Promise<number> {
  const stored = await browser.storage.local.get(STORAGE_KEYS.cursor);
  return (stored[STORAGE_KEYS.cursor] as number | undefined) ?? 0;
}

export async function setCursor(cursor: number): Promise<void> {
  await browser.storage.local.set({ [STORAGE_KEYS.cursor]: cursor });
}

/** Aggiorna il cursore solo se il nuovo valore è maggiore di quello corrente. */
export async function advanceCursor(candidateCursor: number): Promise<void> {
  const current = await getCursor();
  if (candidateCursor > current) {
    await setCursor(candidateCursor);
  }
}
