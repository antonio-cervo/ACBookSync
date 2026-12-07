// Logica PURA: da un evento nativo grezzo (bookmarks.on*) + uno snapshot della mapping
// locale, produce il NodeChangeDto candidato da accodare. Nessuna dipendenza da chrome.storage:
// riceve la mapping già letta, così è testabile senza toccare browser.*.
import { emptyNodeChangeDto, type NodeChangeDto, type NodeType } from "../shared/types";
import type { MappingTable } from "../storage/mappingStore";

export interface NativeCreateInput {
  nativeId: string;
  parentNativeId: string;
  title: string;
  url?: string;
  position: number;
}

export interface NativeUpdateInput {
  nativeId: string;
  title?: string;
  url?: string;
}

export interface NativeMoveInput {
  nativeId: string;
  newParentNativeId: string;
  position: number;
}

export interface NativeDeleteInput {
  nativeId: string;
  /** Guid dei discendenti (già mappati) cancellati insieme al nodo: il server cancella solo questi. */
  knownDescendantGuids?: string[];
}

/** Ritorna null se il parent non è ancora mappato: l'evento va ritentato al prossimo giro. */
export function buildCreateChange(
  node: NativeCreateInput,
  mapping: MappingTable,
  clientChangeId: string,
): NodeChangeDto | null {
  const parentEntry = mapping[node.parentNativeId];
  if (!parentEntry) {
    return null;
  }

  const nodeType: NodeType = node.url ? "Bookmark" : "Folder";

  return {
    ...emptyNodeChangeDto("Create"),
    clientChangeId,
    clientProvisionalId: node.nativeId,
    parentGuid: parentEntry.guid,
    nodeType,
    title: node.title,
    url: node.url ?? null,
    position: node.position,
  };
}

/** Ritorna null se il nodo è una radice canonica (le radici non generano push). */
export function buildUpdateChange(
  node: NativeUpdateInput,
  mapping: MappingTable,
  clientChangeId: string,
): NodeChangeDto | null {
  const entry = mapping[node.nativeId];
  if (entry?.isRoot) {
    return null;
  }

  return {
    ...emptyNodeChangeDto("Update"),
    clientChangeId,
    nodeGuid: entry?.guid ?? null,
    title: node.title ?? null,
    url: node.url ?? null,
  };
}

/**
 * Ritorna null se il nodo è una radice, non è ancora mappato, o il nuovo parent non è
 * ancora mappato. clientKnownParentGuid è il parent registrato in mapping PRIMA di
 * questo spostamento (lastKnownParentGuid), non quello di destinazione.
 */
export function buildMoveChange(
  node: NativeMoveInput,
  mapping: MappingTable,
  clientChangeId: string,
): NodeChangeDto | null {
  const entry = mapping[node.nativeId];
  if (!entry || entry.isRoot) {
    return null;
  }

  const newParentEntry = mapping[node.newParentNativeId];
  if (!newParentEntry) {
    return null;
  }

  return {
    ...emptyNodeChangeDto("Move"),
    clientChangeId,
    nodeGuid: entry.guid,
    parentGuid: newParentEntry.guid,
    clientKnownParentGuid: entry.lastKnownParentGuid,
    position: node.position,
  };
}

export function buildDeleteChange(
  node: NativeDeleteInput,
  mapping: MappingTable,
  clientChangeId: string,
): NodeChangeDto | null {
  const entry = mapping[node.nativeId];
  if (!entry || entry.isRoot) {
    return null;
  }

  return {
    ...emptyNodeChangeDto("Delete"),
    clientChangeId,
    nodeGuid: entry.guid,
    // Sempre valorizzato (anche per i preferiti): una entry con nodeType sbagliato non deve
    // far tornare il server alla cancellazione a cascata completa.
    knownDescendantGuids: node.knownDescendantGuids ?? [],
  };
}
