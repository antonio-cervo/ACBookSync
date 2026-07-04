import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  _resetSuppressionSetForTests,
  consume,
  registerPendingCreate,
  suppress,
  tryConsumePendingCreate,
} from "../src/background/suppressionSet";

describe("suppressionSet", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    _resetSuppressionSetForTests();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("consume ritorna true una sola volta per lo stesso id, poi false (one-shot)", () => {
    suppress("id-1");

    expect(consume("id-1")).toBe(true);
    expect(consume("id-1")).toBe(false);
  });

  it("dopo il timeout di sicurezza l'id torna libero e viene loggato un warning", () => {
    const warnSpy = vi.spyOn(console, "warn").mockImplementation(() => {});

    suppress("id-timeout");
    vi.advanceTimersByTime(8000);

    expect(consume("id-timeout")).toBe(false);
    expect(warnSpy).toHaveBeenCalled();

    warnSpy.mockRestore();
  });

  it("suppress su id diversi non si influenzano a vicenda", () => {
    suppress("id-a");
    suppress("id-b");

    expect(consume("id-a")).toBe(true);
    expect(consume("id-b")).toBe(true);
  });

  it("consume su un id mai soppresso ritorna false", () => {
    expect(consume("id-mai-soppresso")).toBe(false);
  });

  it("tryConsumePendingCreate combacia per contenuto anche se l'evento arriva PRIMA che create() risolva", () => {
    // Riproduce esattamente il bug osservato: registerPendingCreate viene chiamato prima di
    // create(), e l'evento onCreated (simulato qui) può arrivare prima che l'id sia noto al chiamante.
    registerPendingCreate({ parentNativeId: "1", title: "Esempio", url: "https://example.com" });

    const consumed = tryConsumePendingCreate({ parentNativeId: "1", title: "Esempio", url: "https://example.com" });

    expect(consumed).toBe(true);
  });

  it("tryConsumePendingCreate: tollerante a uno slash finale aggiunto da Chrome sui domini nudi", () => {
    registerPendingCreate({ parentNativeId: "1", title: "Esempio", url: "https://example.com" });

    const consumed = tryConsumePendingCreate({ parentNativeId: "1", title: "Esempio", url: "https://example.com/" });

    expect(consumed).toBe(true);
  });

  it("tryConsumePendingCreate: nessun match per contenuto diverso", () => {
    registerPendingCreate({ parentNativeId: "1", title: "Esempio", url: "https://example.com" });

    const consumed = tryConsumePendingCreate({ parentNativeId: "1", title: "Altro titolo", url: "https://example.com" });

    expect(consumed).toBe(false);
  });

  it("tryConsumePendingCreate è one-shot: la stessa attesa non combacia due volte", () => {
    registerPendingCreate({ parentNativeId: "1", title: "Esempio", url: null });

    expect(tryConsumePendingCreate({ parentNativeId: "1", title: "Esempio", url: null })).toBe(true);
    expect(tryConsumePendingCreate({ parentNativeId: "1", title: "Esempio", url: null })).toBe(false);
  });

  it("tryConsumePendingCreate: dopo il timeout di sicurezza l'attesa scade e non combacia più", () => {
    const warnSpy = vi.spyOn(console, "warn").mockImplementation(() => {});

    registerPendingCreate({ parentNativeId: "1", title: "Esempio", url: null });
    vi.advanceTimersByTime(8000);

    expect(tryConsumePendingCreate({ parentNativeId: "1", title: "Esempio", url: null })).toBe(false);
    expect(warnSpy).toHaveBeenCalled();

    warnSpy.mockRestore();
  });
});
