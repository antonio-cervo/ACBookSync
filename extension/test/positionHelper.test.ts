import { describe, expect, it } from "vitest";
import {
  DEFAULT_GAP,
  computeAppendPosition,
  computePositionBetween,
  findInsertionIndex,
  needsRebalance,
} from "../src/sync/positionHelper";

describe("positionHelper", () => {
  it("computeAppendPosition: lista vuota restituisce il gap di default", () => {
    expect(computeAppendPosition(null)).toBe(DEFAULT_GAP);
  });

  it("computeAppendPosition: con massimo esistente aggiunge il gap", () => {
    expect(computeAppendPosition(100)).toBe(100 + DEFAULT_GAP);
  });

  it("computePositionBetween: due valori presenti restituisce la media", () => {
    expect(computePositionBetween(1, 2)).toBe(1.5);
  });

  it("computePositionBetween: solo after sottrae il gap", () => {
    expect(computePositionBetween(null, 100)).toBe(100 - DEFAULT_GAP);
  });

  it("computePositionBetween: solo before aggiunge il gap", () => {
    expect(computePositionBetween(100, null)).toBe(100 + DEFAULT_GAP);
  });

  it("needsRebalance: gap ampio restituisce false", () => {
    expect(needsRebalance(1, 2)).toBe(false);
  });

  it("needsRebalance: gap trascurabile restituisce true", () => {
    expect(needsRebalance(1, 1 + 1e-12)).toBe(true);
  });

  it("findInsertionIndex: posizione target in testa restituisce indice 0", () => {
    expect(findInsertionIndex([65536, 131072], 100)).toBe(0);
  });

  it("findInsertionIndex: posizione target in mezzo restituisce l'indice corretto", () => {
    expect(findInsertionIndex([65536, 131072, 196608], 150000)).toBe(2);
  });

  it("findInsertionIndex: posizione target in coda restituisce la lunghezza della lista", () => {
    expect(findInsertionIndex([65536, 131072], 999999)).toBe(2);
  });
});
