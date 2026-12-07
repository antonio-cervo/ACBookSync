// Ascolta gli eventi nativi bookmarks.on* e li traduce in modifiche accodate per il
// prossimo push, con soppressione delle modifiche appena applicate dal server (prevenzione
// loop) e debounce per raggruppare i burst di modifiche (es. import massivo) in un solo sync.
//
// Un evento non traducibile subito (nodo o cartella non ancora sul server) finisce nella
// retry queue persistente (storage/retryStore.ts) e viene ritentato a ogni ciclo di sync
// (sync/localReconciler.ts) finché il nodo esiste: non viene mai scartato.
import browser, { type Bookmarks } from "webextension-polyfill";
import { logger } from "../shared/logger";
import { buildCreateChange, buildDeleteChange, buildMoveChange, buildUpdateChange } from "../sync/changeBuilder";
import { computeFractionalPositionForIndex } from "../sync/nativePosition";
import { runSyncCycle } from "../sync/syncEngine";
import { getAllMappings, removeMappingSubtree } from "../storage/mappingStore";
import { enqueueChange, hasPendingCreate, purgeQueueForRemovedSubtree } from "../storage/queueStore";
import { addRetry, getRetryQueue, removeRetries } from "../storage/retryStore";
import { consume, tryConsumePendingCreate } from "./suppressionSet";

const DEBOUNCE_MS = 3000;
/** Rilanci ravvicinati del sync finché restano eventi in attesa; poi ci pensa l'alarm periodico. */
const MAX_QUICK_RETRY_ROUNDS = 5;

let debounceTimer: ReturnType<typeof setTimeout> | undefined;
let quickRetryRounds = 0;

function scheduleDebouncedSync(): void {
  quickRetryRounds = 0;
  armDebounce();
}

function armDebounce(): void {
  if (debounceTimer) {
    clearTimeout(debounceTimer);
  }
  debounceTimer = setTimeout(() => {
    debounceTimer = undefined;
    void onDebounceElapsed();
  }, DEBOUNCE_MS);
}

async function onDebounceElapsed(): Promise<void> {
  await runSyncCycle("event");
  const pending = await getRetryQueue();
  if (pending.length > 0 && quickRetryRounds < MAX_QUICK_RETRY_ROUNDS) {
    quickRetryRounds += 1;
    armDebounce();
  }
}

async function handleCreated(id: string, bookmark: Bookmarks.BookmarkTreeNode): Promise<void> {
  if (consume(id)) {
    return;
  }

  const parentNativeId = bookmark.parentId;
  if (!parentNativeId) {
    logger.warn(`onCreated senza parentId per ${id}, ignorato`);
    return;
  }

  // Combacia con una Create appena applicata da un pull (bookmarkApplier), il cui nativeId
  // non era ancora noto al momento della registrazione: è una nostra modifica, non locale.
  if (tryConsumePendingCreate({ parentNativeId, title: bookmark.title, url: bookmark.url ?? null })) {
    return;
  }

  const mapping = await getAllMappings();
  const position = await computeFractionalPositionForIndex(parentNativeId, bookmark.index ?? 0);
  const dto = buildCreateChange(
    { nativeId: id, parentNativeId, title: bookmark.title, url: bookmark.url, position },
    mapping,
    crypto.randomUUID(),
  );

  if (dto) {
    await enqueueChange(id, dto);
  } else {
    await addRetry(id, "create");
  }

  scheduleDebouncedSync();
}

async function handleChanged(id: string, changeInfo: Bookmarks.OnChangedChangeInfoType): Promise<void> {
  if (consume(id)) {
    return;
  }

  const mapping = await getAllMappings();
  const dto = buildUpdateChange({ nativeId: id, title: changeInfo.title, url: changeInfo.url }, mapping, crypto.randomUUID());

  if (dto) {
    await enqueueChange(id, dto);
    scheduleDebouncedSync();
  }
}

async function handleMoved(id: string, moveInfo: Bookmarks.OnMovedMoveInfoType): Promise<void> {
  if (consume(id)) {
    return;
  }

  const mapping = await getAllMappings();
  const entry = mapping[id];
  if (entry?.isRoot) {
    return;
  }

  const parentMapped = mapping[moveInfo.parentId] !== undefined;

  if (entry && parentMapped) {
    const position = await computeFractionalPositionForIndex(moveInfo.parentId, moveInfo.index);
    const dto = buildMoveChange({ nativeId: id, newParentNativeId: moveInfo.parentId, position }, mapping, crypto.randomUUID());
    if (dto) {
      await enqueueChange(id, dto);
    }
  } else if (entry || (await hasPendingCreate(id))) {
    // Nodo noto (o in viaggio verso il server) spostato in una cartella non ancora sul
    // server: lo spostamento si completa quando la cartella avrà il suo guid.
    await addRetry(id, "move");
  } else {
    // Nodo che il server non conosce: va caricato dove si trova adesso.
    await addRetry(id, "create");
  }

  scheduleDebouncedSync();
}

function collectNativeSubtreeIds(node: Bookmarks.BookmarkTreeNode): string[] {
  return [node.id, ...(node.children ?? []).flatMap(collectNativeSubtreeIds)];
}

async function handleRemoved(id: string, removeInfo: Bookmarks.OnRemovedRemoveInfoType): Promise<void> {
  if (consume(id)) {
    // Rimosso perché applicato dal server: la mapping è già stata ripulita da bookmarkApplier.
    return;
  }

  // Chrome emette un solo onRemoved per la radice del sottoalbero, ma removeInfo.node
  // contiene l'intero sottoalbero così com'era: è l'elenco esatto dei nodi cancellati.
  const nativeSubtreeIds = removeInfo.node ? collectNativeSubtreeIds(removeInfo.node) : undefined;

  // Il nodo nativo è comunque sparito: si ripulisce sempre la mapping, indipendentemente
  // dal fatto che si debba o meno inviare un Delete al server.
  const removed = await removeMappingSubtree(id, nativeSubtreeIds);
  const removedNativeIds = new Set([...(nativeSubtreeIds ?? []), ...removed.map((r) => r.nativeId), id]);
  const removedGuids = new Set(removed.map((r) => r.entry.guid));

  await purgeQueueForRemovedSubtree(removedNativeIds, removedGuids);
  await removeRetries(removedNativeIds);

  const rootEntry = removed.find((r) => r.nativeId === id)?.entry;
  if (!rootEntry) {
    return; // mai arrivato sul server: nulla da cancellare
  }

  const knownDescendantGuids = removed.filter((r) => r.nativeId !== id).map((r) => r.entry.guid);
  const dto = buildDeleteChange({ nativeId: id, knownDescendantGuids }, { [id]: rootEntry }, crypto.randomUUID());

  if (dto) {
    await enqueueChange(id, dto);
    scheduleDebouncedSync();
  }
}

export function registerBookmarkEventListeners(): void {
  browser.bookmarks.onCreated.addListener(handleCreated);
  browser.bookmarks.onChanged.addListener(handleChanged);
  browser.bookmarks.onMoved.addListener(handleMoved);
  browser.bookmarks.onRemoved.addListener(handleRemoved);
}
