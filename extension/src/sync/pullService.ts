// Paginazione di GET /api/sync/changes: applica ogni pagina in sequenza (mai in parallelo,
// l'ordine del changelog è significativo) e salva il cursore incrementalmente dopo ogni
// pagina, così un crash a metà non fa ripartire da zero.
import { pullChanges } from "../shared/apiClient";
import type { NodeChangeDto } from "../shared/types";
import { advanceCursor, getCursor } from "../storage/cursorStore";

const PAGE_SIZE = 500;

export async function pullAndApply(
  serverUrl: string,
  token: string,
  applyChange: (change: NodeChangeDto) => Promise<void>,
): Promise<void> {
  let cursor = await getCursor();

  for (;;) {
    const response = await pullChanges(serverUrl, token, cursor, PAGE_SIZE);
    if (response.changes.length === 0 || response.newCursor <= cursor) {
      break;
    }

    for (const change of response.changes) {
      await applyChange(change);
    }

    cursor = response.newCursor;
    await advanceCursor(cursor);
  }
}

/**
 * Scarica TUTTO il changelog da `since` senza applicarlo né toccare il cursore persistito:
 * usato dal first-sync, che deve fare il fold dell'intero changelog prima di decidere cosa fare.
 */
export async function fetchAllChangesSince(
  serverUrl: string,
  token: string,
  since: number,
): Promise<{ changes: NodeChangeDto[]; newCursor: number }> {
  let cursor = since;
  const allChanges: NodeChangeDto[] = [];

  for (;;) {
    const response = await pullChanges(serverUrl, token, cursor, PAGE_SIZE);
    if (response.changes.length === 0 || response.newCursor <= cursor) {
      break;
    }

    allChanges.push(...response.changes);
    cursor = response.newCursor;
  }

  return { changes: allChanges, newCursor: cursor };
}
