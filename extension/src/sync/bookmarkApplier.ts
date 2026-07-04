// Applica un NodeChangeDto ricevuto dal server (pull) sull'albero nativo del browser,
// sopprimendo l'evento nativo corrispondente per non rimandarlo al server in un loop.
import browser from "webextension-polyfill";
import { logger } from "../shared/logger";
import type { NodeChangeDto } from "../shared/types";
import { registerPendingCreate, suppress } from "../background/suppressionSet";
import {
  getAllMappings,
  getMappingByNativeId,
  getNativeIdByGuid,
  removeMappingSubtree,
  setMapping,
  type MappingEntry,
} from "../storage/mappingStore";
import { findInsertionIndex } from "./positionHelper";

export async function applyChangeToNativeTree(change: NodeChangeDto): Promise<void> {
  switch (change.operation) {
    case "Create":
      await applyCreate(change);
      return;
    case "Update":
      await applyUpdate(change);
      return;
    case "Move":
      await applyMove(change);
      return;
    case "Delete":
      await applyDelete(change);
      return;
  }
}

async function computeNativeIndexForPosition(
  parentNativeId: string,
  targetPosition: number,
  excludeNativeId?: string,
): Promise<number> {
  const parentEntry = await getMappingByNativeId(parentNativeId);
  if (!parentEntry) {
    return 0;
  }

  const all = await getAllMappings();
  const siblingPositions = Object.entries(all)
    .filter(([nativeId, entry]) => entry.lastKnownParentGuid === parentEntry.guid && nativeId !== excludeNativeId)
    .map(([, entry]) => entry.lastKnownPosition);

  return findInsertionIndex(siblingPositions, targetPosition);
}

async function applyCreate(change: NodeChangeDto): Promise<void> {
  if (!change.nodeGuid || !change.parentGuid) {
    logger.warn("Create ricevuto dal server senza nodeGuid/parentGuid, ignorato");
    return;
  }

  // Idempotenza: se il guid è già mappato (riapplicazione), non ricreare.
  const existingNativeId = await getNativeIdByGuid(change.nodeGuid);
  if (existingNativeId) {
    return;
  }

  const parentNativeId = await getNativeIdByGuid(change.parentGuid);
  if (!parentNativeId) {
    logger.warn("Parent non ancora mappato in locale per una Create da pull, saltata per ora");
    return;
  }

  const index = await computeNativeIndexForPosition(parentNativeId, change.position ?? 0);
  const isBookmark = change.nodeType === "Bookmark";
  const title = change.title ?? "";
  const url = isBookmark ? (change.url ?? null) : null;

  // Registrata PRIMA di create(): Chrome/Brave dispatchano onCreated prima ancora che la
  // Promise di create() si risolva, quindi un suppress(created.id) chiamato dopo l'await
  // arriverebbe troppo tardi. Il matching avviene per contenuto (nativeId non ancora noto).
  registerPendingCreate({ parentNativeId, title, url });

  const created = await browser.bookmarks.create({
    parentId: parentNativeId,
    title,
    url: url ?? undefined,
    index,
  });

  const entry: MappingEntry = {
    guid: change.nodeGuid,
    nodeType: change.nodeType ?? "Bookmark",
    isRoot: false,
    lastKnownParentGuid: change.parentGuid,
    lastKnownPosition: change.position ?? 0,
    lastKnownTitle: title,
    lastKnownUrl: url,
  };
  await setMapping(created.id, entry);
}

async function applyUpdate(change: NodeChangeDto): Promise<void> {
  if (!change.nodeGuid) {
    return;
  }

  const nativeId = await getNativeIdByGuid(change.nodeGuid);
  if (!nativeId) {
    logger.warn("Update ricevuto per un nodeGuid non mappato in locale, ignorato");
    return;
  }

  suppress(nativeId);
  await browser.bookmarks.update(nativeId, {
    title: change.title ?? undefined,
    url: change.url ?? undefined,
  });

  const entry = await getMappingByNativeId(nativeId);
  if (entry) {
    await setMapping(nativeId, {
      ...entry,
      lastKnownTitle: change.title ?? entry.lastKnownTitle,
      lastKnownUrl: change.url ?? entry.lastKnownUrl,
    });
  }
}

async function applyMove(change: NodeChangeDto): Promise<void> {
  if (!change.nodeGuid || !change.parentGuid) {
    return;
  }

  const nativeId = await getNativeIdByGuid(change.nodeGuid);
  const newParentNativeId = await getNativeIdByGuid(change.parentGuid);
  if (!nativeId || !newParentNativeId) {
    logger.warn("Move ricevuto ma nodo o nuovo parent non mappati in locale, ignorato");
    return;
  }

  const index = await computeNativeIndexForPosition(newParentNativeId, change.position ?? 0, nativeId);

  suppress(nativeId);
  await browser.bookmarks.move(nativeId, { parentId: newParentNativeId, index });

  const entry = await getMappingByNativeId(nativeId);
  if (entry) {
    await setMapping(nativeId, {
      ...entry,
      lastKnownParentGuid: change.parentGuid,
      lastKnownPosition: change.position ?? entry.lastKnownPosition,
    });
  }
}

async function applyDelete(change: NodeChangeDto): Promise<void> {
  if (!change.nodeGuid) {
    return;
  }

  const nativeId = await getNativeIdByGuid(change.nodeGuid);
  if (!nativeId) {
    return; // già assente in locale, no-op idempotente
  }

  suppress(nativeId);
  await browser.bookmarks.removeTree(nativeId);
  await removeMappingSubtree(nativeId);
}
