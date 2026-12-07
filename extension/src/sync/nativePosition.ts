// Stima della posizione frazionaria (lato server) di un nodo nativo a partire dai vicini
// nativi correnti e dalle posizioni note nella mapping.
import browser from "webextension-polyfill";
import { getAllMappings } from "../storage/mappingStore";
import { computePositionBetween } from "./positionHelper";

/** Guarda i vicini nativi correnti (post-evento) per stimare una posizione frazionaria coerente. */
export async function computeFractionalPositionForIndex(parentNativeId: string, targetIndex: number): Promise<number> {
  const children = await browser.bookmarks.getChildren(parentNativeId);
  const mapping = await getAllMappings();

  const beforeId = targetIndex > 0 ? children[targetIndex - 1]?.id : undefined;
  const afterId = children[targetIndex + 1]?.id;

  const before = beforeId ? (mapping[beforeId]?.lastKnownPosition ?? null) : null;
  const after = afterId ? (mapping[afterId]?.lastKnownPosition ?? null) : null;

  return computePositionBetween(before, after);
}
