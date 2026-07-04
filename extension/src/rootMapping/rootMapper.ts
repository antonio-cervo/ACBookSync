// Mapping delle radici native di Chrome/Brave sulle 3 radici canoniche del server.
// Il match è per ID NATIVO, mai per titolo: i titoli sono localizzati (es. "Preferiti"
// in italiano) e quindi inaffidabili come chiave; Chrome/Brave garantiscono invece id
// stabili "1"/"2"/"3" per queste cartelle speciali indipendentemente da lingua/versione.
import browser from "webextension-polyfill";
import { getAllMappings, setManyMappings, type MappingTable } from "../storage/mappingStore";
import { WELL_KNOWN_GUIDS, type CanonicalRoot } from "./wellKnownGuids";

/** "3" (mobile) può essere assente su Chrome desktop: gestito senza errori, semplicemente ignorato. */
const NATIVE_ROOT_ID_MAP: Record<string, CanonicalRoot> = {
  "1": "toolbar",
  "2": "other",
  "3": "mobile",
};

export interface NativeRootMatch {
  nativeId: string;
  title: string;
  canonicalRoot: CanonicalRoot;
}

/** PURA: nessuna dipendenza da browser.*, testabile direttamente. */
export function matchNativeRootsToCanonical(
  children: readonly { id: string; title: string }[],
): NativeRootMatch[] {
  const matches: NativeRootMatch[] = [];
  for (const child of children) {
    const canonicalRoot = NATIVE_ROOT_ID_MAP[child.id];
    if (canonicalRoot) {
      matches.push({ nativeId: child.id, title: child.title, canonicalRoot });
    }
  }
  return matches;
}

/**
 * Registra le radici native mappate (se non già presenti) nella mapping locale, con isRoot:true.
 * Idempotente: chiamata a ogni onInstalled/onStartup e prima di ogni ciclo di sync.
 */
export async function ensureRootMappingsRegistered(): Promise<void> {
  const tree = await browser.bookmarks.getTree();
  const children = tree[0]?.children ?? [];
  const matches = matchNativeRootsToCanonical(children.map((c) => ({ id: c.id, title: c.title ?? "" })));

  const existing = await getAllMappings();
  const toWrite: MappingTable = {};

  for (const match of matches) {
    if (!existing[match.nativeId]) {
      toWrite[match.nativeId] = {
        guid: WELL_KNOWN_GUIDS[match.canonicalRoot],
        nodeType: "Folder",
        isRoot: true,
        lastKnownParentGuid: null,
        lastKnownPosition: 0,
        lastKnownTitle: match.title,
        lastKnownUrl: null,
      };
    }
  }

  if (Object.keys(toWrite).length > 0) {
    await setManyMappings(toWrite);
  }
}
