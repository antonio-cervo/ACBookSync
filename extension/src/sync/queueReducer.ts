// Logica PURA di coalescing della coda di modifiche locali pendenti: nessuna dipendenza
// da chrome.storage/browser.*, testabile direttamente. Per ogni nativeId si mantengono al
// più 3 "slot" (Create, Update, Move) — un Delete cancella tutto il resto per quel nodo.
import type { NodeChangeDto } from "../shared/types";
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
