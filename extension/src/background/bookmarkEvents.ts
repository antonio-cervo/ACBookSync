// Ascolta gli eventi nativi bookmarks.on* e li traduce in modifiche accodate per il
// prossimo push, con soppressione delle modifiche appena applicate dal server (prevenzione
// loop) e debounce per raggruppare i burst di modifiche (es. import massivo) in un solo sync.
import browser, { type Bookmarks } from "webextension-polyfill";
import { logger } from "../shared/logger";
import { buildCreateChange, buildDeleteChange, buildMoveChange, buildUpdateChange } from "../sync/changeBuilder";
import { computePositionBetween } from "../sync/positionHelper";
import { runSyncCycle } from "../sync/syncEngine";
import { getAllMappings, removeMappingSubtree } from "../storage/mappingStore";
import { enqueueChange } from "../storage/queueStore";
import { consume, tryConsumePendingCreate } from "./suppressionSet";

const DEBOUNCE_MS = 3000;
const MAX_RETRY_ATTEMPTS = 5;

let debounceTimer: ReturnType<typeof setTimeout> | undefined;

interface RetryableCreate {
  kind: "create";
  nativeId: string;
  parentNativeId: string;
  title: string;
  url?: string;
  index: number;
  attempts: number;
}

interface RetryableMove {
  kind: "move";
  nativeId: string;
  newParentNativeId: string;
  index: number;
  attempts: number;
}

type RetryableEvent = RetryableCreate | RetryableMove;

/** Eventi il cui parent non era ancora mappato al momento della cattura: ritentati al prossimo giro. */
const retryQueue: RetryableEvent[] = [];

function scheduleDebouncedSync(): void {
  if (debounceTimer) {
    clearTimeout(debounceTimer);
  }
  debounceTimer = setTimeout(() => {
    debounceTimer = undefined;
    void onDebounceElapsed();
  }, DEBOUNCE_MS);
}

async function onDebounceElapsed(): Promise<void> {
  await drainRetryQueue();
  await runSyncCycle("event");
  if (retryQueue.length > 0) {
    // Qualche evento non è ancora risolvibile (parent non ancora mappato): riprova al giro successivo.
    scheduleDebouncedSync();
  }
}

async function drainRetryQueue(): Promise<void> {
  if (retryQueue.length === 0) {
    return;
  }

  const mapping = await getAllMappings();
  const stillPending: RetryableEvent[] = [];

  for (const entry of retryQueue) {
    entry.attempts += 1;
    const resolved =
      entry.kind === "create"
        ? buildCreateChange(
            {
              nativeId: entry.nativeId,
              parentNativeId: entry.parentNativeId,
              title: entry.title,
              url: entry.url,
              position: await computeFractionalPositionForIndex(entry.parentNativeId, entry.index),
            },
            mapping,
            crypto.randomUUID(),
          )
        : buildMoveChange(
            {
              nativeId: entry.nativeId,
              newParentNativeId: entry.newParentNativeId,
              position: await computeFractionalPositionForIndex(entry.newParentNativeId, entry.index),
            },
            mapping,
            crypto.randomUUID(),
          );

    if (resolved) {
      await enqueueChange(entry.nativeId, resolved);
    } else if (entry.attempts < MAX_RETRY_ATTEMPTS) {
      stillPending.push(entry);
    } else {
      logger.warn(`Evento locale scartato dopo ${MAX_RETRY_ATTEMPTS} tentativi: parent mai mappato (nativeId ${entry.nativeId})`);
    }
  }

  retryQueue.length = 0;
  retryQueue.push(...stillPending);
}

/** Guarda i vicini nativi correnti (post-evento) per stimare una posizione frazionaria coerente. */
async function computeFractionalPositionForIndex(parentNativeId: string, targetIndex: number): Promise<number> {
  const children = await browser.bookmarks.getChildren(parentNativeId);
  const mapping = await getAllMappings();

  const beforeId = targetIndex > 0 ? children[targetIndex - 1]?.id : undefined;
  const afterId = children[targetIndex + 1]?.id;

  const before = beforeId ? (mapping[beforeId]?.lastKnownPosition ?? null) : null;
  const after = afterId ? (mapping[afterId]?.lastKnownPosition ?? null) : null;

  return computePositionBetween(before, after);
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

  if (!dto) {
    retryQueue.push({
      kind: "create",
      nativeId: id,
      parentNativeId,
      title: bookmark.title,
      url: bookmark.url,
      index: bookmark.index ?? 0,
      attempts: 0,
    });
  } else {
    await enqueueChange(id, dto);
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
  const position = await computeFractionalPositionForIndex(moveInfo.parentId, moveInfo.index);
  const dto = buildMoveChange({ nativeId: id, newParentNativeId: moveInfo.parentId, position }, mapping, crypto.randomUUID());

  if (!dto) {
    retryQueue.push({ kind: "move", nativeId: id, newParentNativeId: moveInfo.parentId, index: moveInfo.index, attempts: 0 });
  } else {
    await enqueueChange(id, dto);
  }

  scheduleDebouncedSync();
}

async function handleRemoved(id: string): Promise<void> {
  if (consume(id)) {
    // Rimosso perché applicato dal server: la mapping è già stata ripulita da bookmarkApplier.
    return;
  }

  const mapping = await getAllMappings();
  const dto = buildDeleteChange({ nativeId: id }, mapping, crypto.randomUUID());

  // Il nodo nativo è comunque sparito: si ripulisce sempre la mapping, indipendentemente
  // dal fatto che si debba o meno inviare un Delete al server (es. se non era mai stato
  // sincronizzato, dto è null ma la entry di mapping potrebbe comunque esistere per i figli).
  await removeMappingSubtree(id);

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
