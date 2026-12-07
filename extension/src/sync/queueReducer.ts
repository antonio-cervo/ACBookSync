// Logica PURA di coalescing della coda di modifiche locali pendenti: nessuna dipendenza
// da chrome.storage/browser.*, testabile direttamente. Per ogni nativeId si mantengono al
// più 3 "slot" (Create, Update, Move) — un Delete cancella tutto il resto per quel nodo.
import { emptyNodeChangeDto, type NodeChangeDto } from "../shared/types";
import type { PendingChange } from "../storage/queueStore";

interface NodeSlots {
  create?: PendingChange;
  update?: PendingChange;
  move?: PendingChange;
}

function collectSlots(items: readonly PendingChange[]): NodeSlots {
  const slots: NodeSlots = {};
  for (const item of items) {
    if (item.change.operation === "Create") {
      slots.create = item;
    } else if (item.change.operation === "Update") {
      slots.update = item;
    } else if (item.change.operation === "Move") {
      slots.move = item;
    }
    // Un Delete pendente non dovrebbe coesistere con altri slot per lo stesso nativeId:
    // il ramo "candidate.operation === Delete" qui sotto rimuove sempre tutto prima di aggiungerlo.
  }
  return slots;
}

function slotsToItems(slots: NodeSlots): PendingChange[] {
  return [slots.create, slots.update, slots.move].filter((item): item is PendingChange => item !== undefined);
}

function wrap(nativeId: string, change: NodeChangeDto, enqueuedAt: number, attempts = 0): PendingChange {
  return { nativeId, change, enqueuedAt, attempts };
}

/**
 * Applica un nuovo evento locale (candidate) alla coda esistente, con coalescing sullo
 * stesso nativeId:
 * - Create + Update  -> resta una sola Create con i campi aggiornati.
 * - Create + Delete  -> si annullano a vicenda (il nodo non è mai stato sincronizzato).
 * - Update + Update  -> merge dei campi, stesso clientChangeId originale.
 * - Move + Move      -> un solo Move finale (parentGuid/position più recenti), ma
 *                       clientKnownParentGuid preservato dal PRIMO Move in coda (è il parent
 *                       realmente noto all'inizio della sequenza, non uno stato intermedio).
 * - Operazioni su nativeId diversi non si toccano mai tra loro.
 */
export function applyCandidateToQueue(
  queue: readonly PendingChange[],
  nativeId: string,
  candidate: NodeChangeDto,
  now: number = Date.now(),
): PendingChange[] {
  const otherItems = queue.filter((item) => item.nativeId !== nativeId);
  const nodeItems = queue.filter((item) => item.nativeId === nativeId);
  const slots = collectSlots(nodeItems);

  if (candidate.operation === "Delete") {
    if (slots.create) {
      // Creato e cancellato prima di ogni sync: nulla da inviare al server.
      return otherItems;
    }
    return [...otherItems, wrap(nativeId, candidate, now)];
  }

  if (candidate.operation === "Create") {
    // Non dovrebbe già esistere un item per questo nativeId; per sicurezza si sostituisce tutto.
    return [...otherItems, wrap(nativeId, candidate, now)];
  }

  if (candidate.operation === "Update") {
    if (!candidate.nodeGuid && !slots.create) {
      // Nodo mai arrivato sul server e senza una Create in coda: un Update senza nodeGuid
      // verrebbe solo rifiutato. Il nodo verrà caricato con i dati correnti dalla
      // riconciliazione dei nodi non mappati (vedi unmappedReconciler.ts).
      return [...queue];
    }
    if (slots.create) {
      slots.create = wrap(
        nativeId,
        {
          ...slots.create.change,
          title: candidate.title ?? slots.create.change.title,
          url: candidate.url ?? slots.create.change.url,
        },
        slots.create.enqueuedAt,
        slots.create.attempts,
      );
    } else if (slots.update) {
      slots.update = wrap(
        nativeId,
        {
          ...slots.update.change,
          title: candidate.title ?? slots.update.change.title,
          url: candidate.url ?? slots.update.change.url,
        },
        slots.update.enqueuedAt,
        slots.update.attempts,
      );
    } else {
      slots.update = wrap(nativeId, candidate, now);
    }
    return [...otherItems, ...slotsToItems(slots)];
  }

  // candidate.operation === "Move"
  if (!candidate.nodeGuid && !slots.create) {
    // Spostamento di un nodo che il server non conosce e senza Create in coda: non c'è
    // nulla da spostare sul server. Il nodo verrà caricato dove si trova ora dalla
    // riconciliazione dei nodi non mappati.
    return [...queue];
  }
  if (slots.create) {
    slots.create = wrap(
      nativeId,
      { ...slots.create.change, parentGuid: candidate.parentGuid, position: candidate.position },
      slots.create.enqueuedAt,
      slots.create.attempts,
    );
  } else if (slots.move) {
    slots.move = wrap(
      nativeId,
      {
        ...slots.move.change,
        parentGuid: candidate.parentGuid,
        position: candidate.position,
        // clientKnownParentGuid NON sovrascritto: resta quello del primo Move già in coda.
      },
      slots.move.enqueuedAt,
      slots.move.attempts,
    );
  } else {
    slots.move = wrap(nativeId, candidate, now);
  }
  return [...otherItems, ...slotsToItems(slots)];
}

/** Una modifica inviata al server e confermata (ack con clientChangeId). */
export interface SettledChange {
  /** Copia esatta dell'item così com'era quando è stato inviato. */
  sent: PendingChange;
  /** Guid assegnato dal server (solo per Create andate a buon fine). */
  assignedGuid: string | null;
}

function sameChange(a: NodeChangeDto, b: NodeChangeDto): boolean {
  return JSON.stringify(a) === JSON.stringify(b);
}

/**
 * Toglie dalla coda le modifiche confermate dal server.
 *
 * Un item va tolto solo se è ancora identico a quello inviato. Mentre la richiesta era in
 * volo, un nuovo evento locale sullo stesso nodo può essersi fuso nell'item (coalescing,
 * stesso clientChangeId): togliendolo per clientChangeId si perderebbe in silenzio la
 * modifica più recente, che il server non ha mai ricevuto. In quel caso l'item resta e
 * viene "rinnovato":
 * - Create confermata e poi modificata: diventa un Update e/o un Move sul guid assegnato,
 *   con i soli campi cambiati (rimandare la Create con lo stesso id darebbe AlreadyApplied
 *   e le modifiche nuove verrebbero ignorate; con un id nuovo duplicherebbe il nodo);
 * - Update/Move/Delete: resta con un clientChangeId nuovo, così il server lo applica
 *   invece di rispondere AlreadyApplied. Il contenuto è lo stato finale completo, quindi
 *   riapplicarlo è sicuro.
 */
export function settleAcknowledged(
  queue: readonly PendingChange[],
  settled: readonly SettledChange[],
  newId: () => string,
): PendingChange[] {
  let next = [...queue];

  for (const { sent, assignedGuid } of settled) {
    const index = next.findIndex((item) => item.change.clientChangeId === sent.change.clientChangeId);
    if (index < 0) {
      continue;
    }

    const current = next[index]!;
    if (sameChange(current.change, sent.change)) {
      next = [...next.slice(0, index), ...next.slice(index + 1)];
      continue;
    }

    let replacements: PendingChange[];
    if (sent.change.operation === "Create" && current.change.operation === "Create") {
      replacements = assignedGuid ? followUpsAfterCreate(current, sent.change, assignedGuid, newId) : [];
    } else {
      replacements = [{ ...current, change: { ...current.change, clientChangeId: newId() } }];
    }

    next = [...next.slice(0, index), ...replacements, ...next.slice(index + 1)];
  }

  return next;
}

function followUpsAfterCreate(
  current: PendingChange,
  sent: NodeChangeDto,
  assignedGuid: string,
  newId: () => string,
): PendingChange[] {
  const result: PendingChange[] = [];
  const now = current.enqueuedAt;

  if (current.change.title !== sent.title || current.change.url !== sent.url) {
    result.push(
      wrap(
        current.nativeId,
        {
          ...emptyNodeChangeDto("Update"),
          clientChangeId: newId(),
          nodeGuid: assignedGuid,
          title: current.change.title,
          url: current.change.url,
        },
        now,
      ),
    );
  }

  if (current.change.parentGuid !== sent.parentGuid || current.change.position !== sent.position) {
    result.push(
      wrap(
        current.nativeId,
        {
          ...emptyNodeChangeDto("Move"),
          clientChangeId: newId(),
          nodeGuid: assignedGuid,
          parentGuid: current.change.parentGuid,
          clientKnownParentGuid: sent.parentGuid,
          position: current.change.position,
        },
        now,
      ),
    );
  }

  return result;
}

/**
 * Dopo la cancellazione locale di un sottoalbero: toglie le modifiche pendenti dei nodi
 * rimossi (non ha senso mandare Update/Move di nodi che non esistono più, e il server
 * ripristinerebbe la cartella cancellata) e le Create che puntavano dentro il sottoalbero.
 */
export function purgeRemovedSubtree(
  queue: readonly PendingChange[],
  removedNativeIds: ReadonlySet<string>,
  removedGuids: ReadonlySet<string>,
): PendingChange[] {
  return queue.filter((item) => {
    if (item.change.operation === "Delete") {
      return true;
    }
    if (removedNativeIds.has(item.nativeId)) {
      return false;
    }
    return !(item.change.operation === "Create" && item.change.parentGuid && removedGuids.has(item.change.parentGuid));
  });
}
