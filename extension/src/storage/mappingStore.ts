// Tabella di mapping locale: id nativo del browser <-> Guid assegnato dal server.
// Necessaria perché gli id nativi di Chrome/Brave sono locali al profilo e non portabili
// tra browser diversi. L'indice inverso (guid -> nativeId) non è persistito: si deriva
// in memoria al bisogno, costo trascurabile per un albero di bookmark tipico.
import browser from "webextension-polyfill";
import type { NodeType } from "../shared/types";
import { STORAGE_KEYS } from "./keys";

export interface MappingEntry {
  guid: string;
  nodeType: NodeType;
  /** True solo per le 3 radici canoniche (toolbar/other/mobile). */
  isRoot: boolean;
  lastKnownParentGuid: string | null;
  lastKnownPosition: number;
  lastKnownTitle: string;
  lastKnownUrl: string | null;
}

export type MappingTable = Record<string, MappingEntry>;

export async function getAllMappings(): Promise<MappingTable> {
  const stored = await browser.storage.local.get(STORAGE_KEYS.mapping);
  return (stored[STORAGE_KEYS.mapping] as MappingTable | undefined) ?? {};
}

export async function getMappingByNativeId(nativeId: string): Promise<MappingEntry | undefined> {
  const all = await getAllMappings();
  return all[nativeId];
}

export async function getNativeIdByGuid(guid: string): Promise<string | undefined> {
  const all = await getAllMappings();
  return Object.entries(all).find(([, entry]) => entry.guid === guid)?.[0];
}

export async function setMapping(nativeId: string, entry: MappingEntry): Promise<void> {
  const all = await getAllMappings();
  all[nativeId] = entry;
  await browser.storage.local.set({ [STORAGE_KEYS.mapping]: all });
}

/** Scrittura in blocco: più efficiente di tante setMapping durante il first-sync. */
export async function setManyMappings(entries: MappingTable): Promise<void> {
  const all = await getAllMappings();
  await browser.storage.local.set({ [STORAGE_KEYS.mapping]: { ...all, ...entries } });
}

/**
 * Rimuove la entry di un nativeId e, ricorsivamente, tutti i suoi discendenti registrati
 * nella mapping (non nell'albero nativo: Chrome emette un solo onRemoved per la radice
 * del sottoalbero rimosso, quindi qui si cammina la struttura logica del mapping stesso).
 * Ritorna gli id nativi effettivamente rimossi.
 */
export async function removeMappingSubtree(nativeId: string): Promise<string[]> {
  const all = await getAllMappings();
  const removed: string[] = [];

  function collect(id: string): void {
    const entry = all[id];
    if (!entry) {
      return;
    }
    removed.push(id);
    const childIds = Object.entries(all)
      .filter(([childId, childEntry]) => childId !== id && childEntry.lastKnownParentGuid === entry.guid)
      .map(([childId]) => childId);
    delete all[id];
    for (const childId of childIds) {
      collect(childId);
    }
  }

  collect(nativeId);
  await browser.storage.local.set({ [STORAGE_KEYS.mapping]: all });
  return removed;
}
