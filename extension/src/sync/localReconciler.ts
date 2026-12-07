// Traduce in modifiche per il server gli eventi locali rimasti in sospeso (retry queue
// persistente) e ritrova i nodi locali che il server non conosce.
//
// Prima uno spostamento non traducibile subito (preferito o cartella di destinazione non
// ancora nella mapping) veniva ritentato 5 volte, solo in memoria, e poi scartato: in
// Chrome il preferito risultava spostato, sul server no, e se poi si cancellava la vecchia
// cartella il server lo cancellava insieme a lei. Ora nessun evento viene scartato finché
// il nodo esiste, e i nodi mai arrivati sul server vengono caricati dove si trovano.
import browser, { type Bookmarks } from "webextension-polyfill";
import { logger } from "../shared/logger";
import { emptyNodeChangeDto } from "../shared/types";
import { getAllMappings, repairDuplicateGuidMappings, type MappingTable } from "../storage/mappingStore";
import { enqueueChange, getQueue, hasPendingCreate } from "../storage/queueStore";
import {
  addRetries,
  getRejectedCreates,
  getRetryQueue,
  updateRetryQueue,
  type RetryEntry,
} from "../storage/retryStore";
import { buildCreateChange, buildMoveChange } from "./changeBuilder";
import { computeFractionalPositionForIndex } from "./nativePosition";
import { findUnmappedNodes } from "./unmappedScan";

/** Oltre questa soglia di tentativi si avvisa nel log (l'evento resta comunque in attesa). */
const ATTEMPTS_WARNING_THRESHOLD = 10;

async function getNativeNode(nativeId: string): Promise<Bookmarks.BookmarkTreeNode | null> {
  try {
    const [node] = await browser.bookmarks.get(nativeId);
    return node ?? null;
  } catch {
    return null; // il nodo non esiste più
  }
}

function mappedSiblingGuids(mapping: MappingTable, parentGuid: string): string[] {
  return Object.values(mapping)
    .filter((entry) => entry.lastKnownParentGuid === parentGuid)
    .map((entry) => entry.guid);
}

type RetryOutcome = "done" | "keep";

async function processRetry(entry: RetryEntry): Promise<RetryOutcome> {
  const node = await getNativeNode(entry.nativeId);
  if (!node || !node.parentId) {
    return "done"; // nodo cancellato nel frattempo: lo gestisce onRemoved
  }

  const mapping = await getAllMappings();
  const nodeEntry = mapping[node.id];
  if (nodeEntry?.isRoot) {
    return "done";
  }

  const parentEntry = mapping[node.parentId];
  if (!parentEntry) {
    return "keep"; // la cartella che lo contiene non è ancora sul server
  }

  const position = await computeFractionalPositionForIndex(node.parentId, node.index ?? 0);

  if (nodeEntry) {
    if (entry.kind === "create" && nodeEntry.lastKnownParentGuid === parentEntry.guid) {
      return "done"; // è già arrivato sul server dove si trova adesso
    }
    const dto = buildMoveChange({ nativeId: node.id, newParentNativeId: node.parentId, position }, mapping, crypto.randomUUID());
    if (dto) {
      await enqueueChange(node.id, dto);
    }
    return "done";
  }

  if (await hasPendingCreate(node.id)) {
    // Nodo in viaggio verso il server: si aggiorna la sua Create con la posizione attuale.
    await enqueueChange(node.id, {
      ...emptyNodeChangeDto("Move"),
      clientChangeId: crypto.randomUUID(),
      parentGuid: parentEntry.guid,
      position,
    });
    return "done";
  }

  const dto = buildCreateChange(
    { nativeId: node.id, parentNativeId: node.parentId, title: node.title, url: node.url, position },
    mapping,
    crypto.randomUUID(),
  );
  if (!dto) {
    return "keep";
  }
  if (entry.adopt) {
    dto.adoptExistingExcept = mappedSiblingGuids(mapping, parentEntry.guid);
  }
  await enqueueChange(node.id, dto);
  return "done";
}

/**
 * Prova a tradurre ogni entry della retry queue in una modifica in coda. Le entry ancora
 * irrisolvibili restano, con il contatore dei tentativi aumentato. Ritorna quante entry
 * sono state risolte.
 */
export async function drainRetryQueue(): Promise<number> {
  const entries = await getRetryQueue();
  if (entries.length === 0) {
    return 0;
  }

  const done = new Set<string>();
  const kept = new Set<string>();

  for (const entry of entries) {
    const outcome = await processRetry(entry);
    (outcome === "done" ? done : kept).add(entry.nativeId);

    if (outcome === "keep" && entry.attempts + 1 === ATTEMPTS_WARNING_THRESHOLD) {
      logger.warn(
        `Modifica locale in attesa da ${ATTEMPTS_WARNING_THRESHOLD} tentativi (nativeId ${entry.nativeId}, ${entry.kind}): ` +
          "la cartella che lo contiene non è ancora sul server",
      );
    }
  }

  // Si aggiornano solo le entry elaborate qui: quelle aggiunte nel frattempo dagli eventi restano intatte.
  await updateRetryQueue((queue) =>
    queue
      .filter((entry) => !done.has(entry.nativeId))
      .map((entry) => (kept.has(entry.nativeId) ? { ...entry, attempts: entry.attempts + 1 } : entry)),
  );

  return done.size;
}

/**
 * Cerca nell'albero nativo i nodi che non sono nella mapping e non sono già in lavorazione,
 * e li mette nella retry queue come Create (con adozione di un eventuale nodo uguale già
 * sul server, per non creare doppioni se si era perso solo il collegamento).
 */
export async function reconcileUnmappedNodes(now: number = Date.now()): Promise<number> {
  const unlinked = await repairDuplicateGuidMappings();
  if (unlinked.length > 0) {
    logger.warn(`${unlinked.length} nodi locali condividevano il guid con un altro nodo: scollegati, verranno caricati a parte`);
  }

  const [tree, mapping, queue, retries, rejected] = await Promise.all([
    browser.bookmarks.getTree(),
    getAllMappings(),
    getQueue(),
    getRetryQueue(),
    getRejectedCreates(),
  ]);

  const inProgress = new Set<string>([
    ...queue.filter((item) => item.change.operation === "Create").map((item) => item.nativeId),
    ...retries.map((entry) => entry.nativeId),
  ]);

  const unmapped = findUnmappedNodes(tree[0]?.children ?? [], mapping, inProgress, rejected, now);
  if (unmapped.length > 0) {
    logger.warn(`Trovati ${unmapped.length} nodi locali non collegati al server: li carico`);
    await addRetries(unmapped, "create", { adopt: true, now });
  }
  return unmapped.length;
}
