// Logica PURA di dedup per il first-sync (opzione "unisci locale e server"): il matching
// è sempre per-parent (mai globale sull'intero albero), così due nodi identici in cartelle
// diverse restano distinti correttamente. Il chiamante è responsabile di passare solo i
// fratelli server già filtrati per lo stesso parentGuid.
import type { LiveNode } from "../sync/changelogFold";

export interface MatchableLocalNode {
  title: string;
  url?: string;
}

/** Bookmark: stesso url E stesso titolo nella stessa cartella = duplicato. */
export function matchBookmark(local: MatchableLocalNode, serverSiblings: readonly LiveNode[]): LiveNode | undefined {
  return serverSiblings.find(
    (candidate) => candidate.nodeType === "Bookmark" && candidate.url === (local.url ?? null) && candidate.title === local.title,
  );
}

/** Cartella: stesso titolo nella stessa cartella padre = stessa cartella, riusa il mapping. */
export function matchFolder(local: MatchableLocalNode, serverSiblings: readonly LiveNode[]): LiveNode | undefined {
  return serverSiblings.find((candidate) => candidate.nodeType === "Folder" && candidate.title === local.title);
}
