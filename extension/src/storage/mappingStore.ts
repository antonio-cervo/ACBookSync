// Tabella di mapping locale: id nativo del browser <-> Guid assegnato dal server.
// Necessaria perché gli id nativi di Chrome/Brave sono locali al profilo e non portabili
// tra browser diversi. L'indice inverso (guid -> nativeId) non è persistito: si deriva
// in memoria al bisogno, costo trascurabile per un albero di bookmark tipico.
//
// Tutte le scritture passano da withStorageLock (vedi storageMutex.ts): la tabella è un
// unico oggetto in storage e due scritture sovrapposte si cancellerebbero a vicenda.
import browser from "webextension-polyfill";
import type { NodeType } from "../shared/types";
import { STORAGE_KEYS } from "./keys";
import { withStorageLock } from "./storageMutex";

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

export interface RemovedMapping {
  nativeId: string;
  entry: MappingEntry;
}

export async function getAllMappings(): Promise<MappingTable> {
  const stored = await browser.storage.local.get(STORAGE_KEYS.mapping);
  return (stored[STORAGE_KEYS.mapping] as MappingTable | undefined) ?? {};
}

async function writeAllMappings(all: MappingTable): Promise<void> {
  await browser.storage.local.set({ [STORAGE_KEYS.mapping]: all });
}

export async function getMappingByNativeId(nativeId: string): Promise<MappingEntry | undefined> {
  const all = await getAllMappings();
  return all[nativeId];
}

export async function getNativeIdByGuid(guid: string): Promise<string | undefined> {
  const all = await getAllMappings();
  return Object.entries(all).find(([, entry]) => entry.guid === guid)?.[0];
}

export function setMapping(nativeId: string, entry: MappingEntry): Promise<void> {
  return withStorageLock(async () => {
    const all = await getAllMappings();
    all[nativeId] = entry;
    await writeAllMappings(all);
  });
}

/**
 * Aggiorna alcuni campi di una entry esistente, leggendola e riscrivendola nello stesso
 * passo della fila: evita il "leggi entry, await, setMapping({...entry})" che può
 * riscrivere una versione vecchia della entry. Se la entry non esiste non fa nulla.
 */
export function patchMapping(nativeId: string, patch: Partial<MappingEntry>): Promise<void> {
  return withStorageLock(async () => {
    const all = await getAllMappings();
    const entry = all[nativeId];
    if (!entry) {
      return;
    }
    all[nativeId] = { ...entry, ...patch };
    await writeAllMappings(all);
  });
}

/** Scrittura in blocco: più efficiente di tante setMapping durante il first-sync. */
export function setManyMappings(entries: MappingTable): Promise<void> {
  return withStorageLock(async () => {
    const all = await getAllMappings();
    await writeAllMappings({ ...all, ...entries });
  });
}

/** Raccoglie nativeId e discendenti seguendo la struttura logica della mapping (lastKnownParentGuid). */
export function collectMappedSubtree(all: MappingTable, nativeId: string): string[] {
  const collected: string[] = [];
  const visited = new Set<string>();

  function collect(id: string): void {
    const entry = all[id];
    if (!entry || visited.has(id)) {
      return;
    }
    visited.add(id);
    collected.push(id);
    for (const [childId, childEntry] of Object.entries(all)) {
      if (childId !== id && childEntry.lastKnownParentGuid === entry.guid) {
        collect(childId);
      }
    }
  }

  collect(nativeId);
  return collected;
}

/**
 * Rimuove la entry di un nativeId e dei suoi discendenti. Ritorna le entry rimosse.
 *
 * Se è noto l'elenco esatto dei nodi nativi rimossi (nativeSubtreeIds, ricavato da
 * removeInfo.node di onRemoved), si rimuovono solo quelli: è l'informazione corretta,
 * perché un nodo spostato fuori dalla cartella in locale ma non ancora confermato dal
 * server ha ancora lastKnownParentGuid = cartella, e seguendo la mapping verrebbe
 * scollegato per errore. Senza l'elenco (es. rimozione applicata da un pull) si cammina
 * la struttura logica della mapping.
 */
export function removeMappingSubtree(nativeId: string, nativeSubtreeIds?: readonly string[]): Promise<RemovedMapping[]> {
  return withStorageLock(async () => {
    const all = await getAllMappings();
    const ids = nativeSubtreeIds ?? collectMappedSubtree(all, nativeId);

    const removed: RemovedMapping[] = [];
    for (const id of ids) {
      const entry = all[id];
      if (entry) {
        removed.push({ nativeId: id, entry });
        delete all[id];
      }
    }

    await writeAllMappings(all);
    return removed;
  });
}

/** Logica pura: id nativi da scollegare perché condividono il guid con un altro nodo (si tiene il primo). */
export function findDuplicateGuidMappings(all: MappingTable): string[] {
  const seen = new Set<string>();
  const duplicates: string[] = [];
  const ids = Object.keys(all).sort((a, b) => Number(a) - Number(b) || a.localeCompare(b));
  for (const id of ids) {
    const guid = all[id]!.guid;
    if (seen.has(guid)) {
      duplicates.push(id);
    } else {
      seen.add(guid);
    }
  }
  return duplicates;
}

/**
 * Ripara le mapping in cui più nodi nativi puntano allo stesso guid (prodotte dal vecchio
 * dedup del first-sync con preferiti doppi): tiene il collegamento del primo e scollega
 * gli altri, che la riconciliazione caricherà come nodi a sé. Ritorna gli id scollegati.
 */
export function repairDuplicateGuidMappings(): Promise<string[]> {
  return withStorageLock(async () => {
    const all = await getAllMappings();
    const duplicates = findDuplicateGuidMappings(all);
    if (duplicates.length > 0) {
      for (const id of duplicates) {
        delete all[id];
      }
      await writeAllMappings(all);
    }
    return duplicates;
  });
}
