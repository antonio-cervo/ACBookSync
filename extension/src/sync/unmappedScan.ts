// Logica PURA della riconciliazione: trova nell'albero nativo i nodi che non sono nella
// mapping, cioè che il server non conosce (o di cui si è perso il collegamento). Nessuna
// dipendenza da chrome.storage/browser.*, testabile direttamente.
import type { MappingTable } from "../storage/mappingStore";
import type { RejectedCreates } from "../storage/retryStore";

/** Sottoinsieme di Bookmarks.BookmarkTreeNode usato dalla scansione. */
export interface ScanNode {
  id: string;
  title: string;
  url?: string;
  dateAdded?: number;
  unmodifiable?: string;
  children?: ScanNode[];
}

/** Un nodo appena creato potrebbe essere ancora in mano al suo gestore onCreated. */
export const UNMAPPED_GRACE_MS = 30 * 1000;

/** Dopo un rifiuto del server, la Create non si ritenta per un giorno (eviterebbe un rifiuto a ogni ciclo). */
export const REJECTED_COOLDOWN_MS = 24 * 60 * 60 * 1000;

/**
 * Ritorna gli id nativi dei nodi non mappati sotto le radici mappate, in ordine di visita
 * (prima i genitori). Si salta:
 * - ciò che è già in lavorazione (Create in coda o entry nella retry queue);
 * - i nodi creati da meno di UNMAPPED_GRACE_MS;
 * - i nodi la cui Create è stata rifiutata da meno di REJECTED_COOLDOWN_MS;
 * - i nodi non modificabili (es. preferiti gestiti dall'amministratore) e le radici non
 *   mappate, che non fanno parte della sincronizzazione.
 */
export function findUnmappedNodes(
  topLevel: readonly ScanNode[],
  mapping: MappingTable,
  inProgress: ReadonlySet<string>,
  rejected: RejectedCreates,
  now: number,
): string[] {
  const found: string[] = [];

  function visit(node: ScanNode): void {
    if (node.unmodifiable) {
      return;
    }

    const isCandidate =
      !mapping[node.id] &&
      !inProgress.has(node.id) &&
      !(node.dateAdded !== undefined && now - node.dateAdded < UNMAPPED_GRACE_MS) &&
      !(rejected[node.id] !== undefined && now - rejected[node.id]! < REJECTED_COOLDOWN_MS);

    if (isCandidate) {
      found.push(node.id);
    }

    for (const child of node.children ?? []) {
      visit(child);
    }
  }

  for (const root of topLevel) {
    if (!mapping[root.id]) {
      continue;
    }
    for (const child of root.children ?? []) {
      visit(child);
    }
  }

  return found;
}
