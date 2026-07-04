// Specchio TypeScript di FractionalIndexService.cs: calcola posizioni frazionarie per
// l'ordinamento dei fratelli senza dover riassegnare gli indici degli altri nodi.

export const DEFAULT_GAP = 65536;
const REBALANCE_THRESHOLD = 1e-9;

export function computeAppendPosition(currentMax: number | null): number {
  return currentMax !== null ? currentMax + DEFAULT_GAP : DEFAULT_GAP;
}

export function computePositionBetween(before: number | null, after: number | null): number {
  if (before === null && after === null) {
    return DEFAULT_GAP;
  }
  if (before === null) {
    return (after as number) - DEFAULT_GAP;
  }
  if (after === null) {
    return before + DEFAULT_GAP;
  }
  return (before + after) / 2;
}

export function needsRebalance(before: number, after: number): boolean {
  return after - before < REBALANCE_THRESHOLD;
}

/**
 * Dato l'insieme delle posizioni frazionarie dei fratelli (esclusi eventuali nodi da
 * ignorare, es. il nodo stesso durante un move) e una posizione target, ritorna l'indice
 * nativo (0-based) in cui il nodo va inserito nell'albero del browser.
 */
export function findInsertionIndex(siblingPositions: readonly number[], targetPosition: number): number {
  return siblingPositions.filter((position) => position < targetPosition).length;
}
