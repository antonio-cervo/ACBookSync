import { describe, expect, it } from "vitest";
import { matchNativeRootsToCanonical } from "../src/rootMapping/rootMapper";

describe("rootMapper.matchNativeRootsToCanonical", () => {
  it("mappa gli id nativi 1/2/3 sui 3 Guid canonici indipendentemente dal titolo localizzato", () => {
    const children = [
      { id: "1", title: "Barra dei Preferiti" },
      { id: "2", title: "Altri Preferiti" },
      { id: "3", title: "Preferiti da dispositivi mobili" },
    ];

    const matches = matchNativeRootsToCanonical(children);

    expect(matches).toEqual([
      { nativeId: "1", title: "Barra dei Preferiti", canonicalRoot: "toolbar" },
      { nativeId: "2", title: "Altri Preferiti", canonicalRoot: "other" },
      { nativeId: "3", title: "Preferiti da dispositivi mobili", canonicalRoot: "mobile" },
    ]);
  });

  it("id mobile (3) assente tra i children: nessuna voce mobile, nessun errore", () => {
    const children = [
      { id: "1", title: "Bookmarks bar" },
      { id: "2", title: "Other bookmarks" },
    ];

    const matches = matchNativeRootsToCanonical(children);

    expect(matches).toHaveLength(2);
    expect(matches.some((m) => m.canonicalRoot === "mobile")).toBe(false);
  });

  it("nessun matching per id sconosciuti", () => {
    const children = [{ id: "7", title: "Cartella qualsiasi" }];

    const matches = matchNativeRootsToCanonical(children);

    expect(matches).toEqual([]);
  });

  it("mappa gli id nativi di Firefox (toolbar_____/unfiled_____/mobile______) sui 3 Guid canonici", () => {
    const children = [
      { id: "toolbar_____", title: "Barra dei segnalibri" },
      { id: "unfiled_____", title: "Altri segnalibri" },
      { id: "mobile______", title: "Segnalibri da cellulare" },
    ];

    const matches = matchNativeRootsToCanonical(children);

    expect(matches).toEqual([
      { nativeId: "toolbar_____", title: "Barra dei segnalibri", canonicalRoot: "toolbar" },
      { nativeId: "unfiled_____", title: "Altri segnalibri", canonicalRoot: "other" },
      { nativeId: "mobile______", title: "Segnalibri da cellulare", canonicalRoot: "mobile" },
    ]);
  });

  it("il Menu dei segnalibri di Firefox (menu________) viene ignorato senza errori: non sincronizzato", () => {
    const children = [
      { id: "toolbar_____", title: "Barra dei segnalibri" },
      { id: "menu________", title: "Menu dei segnalibri" },
    ];

    const matches = matchNativeRootsToCanonical(children);

    expect(matches).toHaveLength(1);
    expect(matches.some((m) => m.nativeId === "menu________")).toBe(false);
  });
});
