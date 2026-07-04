import { describe, expect, it } from "vitest";
import { matchBookmark, matchFolder } from "../src/firstSync/dedupMatcher";
import type { LiveNode } from "../src/sync/changelogFold";

function liveNode(partial: Partial<LiveNode>): LiveNode {
  return {
    guid: "guid",
    parentGuid: "parent-a",
    nodeType: "Bookmark",
    title: "Titolo",
    url: null,
    position: 0,
    ...partial,
  };
}

describe("dedupMatcher", () => {
  it("matchBookmark: stesso url e titolo nello stesso parent -> match positivo", () => {
    const server = [liveNode({ guid: "g1", title: "Esempio", url: "https://example.com", parentGuid: "parent-a" })];

    const match = matchBookmark({ title: "Esempio", url: "https://example.com" }, server);

    expect(match?.guid).toBe("g1");
  });

  it("matchBookmark: stesso url ma titolo diverso -> nessun match", () => {
    const server = [liveNode({ guid: "g1", title: "Altro titolo", url: "https://example.com" })];

    const match = matchBookmark({ title: "Esempio", url: "https://example.com" }, server);

    expect(match).toBeUndefined();
  });

  it("matchBookmark: stesso titolo ma url diverso -> nessun match", () => {
    const server = [liveNode({ guid: "g1", title: "Esempio", url: "https://other.example.com" })];

    const match = matchBookmark({ title: "Esempio", url: "https://example.com" }, server);

    expect(match).toBeUndefined();
  });

  it("matchFolder: stesso titolo -> match, mapping riusabile", () => {
    const server = [liveNode({ guid: "g2", nodeType: "Folder", title: "Cartella", url: null })];

    const match = matchFolder({ title: "Cartella" }, server);

    expect(match?.guid).toBe("g2");
  });

  it("matchFolder: titolo diverso -> nessun match", () => {
    const server = [liveNode({ guid: "g2", nodeType: "Folder", title: "Altra cartella", url: null })];

    const match = matchFolder({ title: "Cartella" }, server);

    expect(match).toBeUndefined();
  });

  it("il confronto è sempre per-cartella: i chiamanti filtrano già per parentGuid, quindi due nodi identici in parent diversi non vengono mai passati insieme", () => {
    // Il modulo non conosce il parentGuid dei nodi locali: la responsabilità del filtro
    // per-parent è del chiamante (mergeChildren), qui verifichiamo solo che, a parità di
    // lista già filtrata, il match funzioni normalmente.
    const server = [liveNode({ guid: "g3", title: "Esempio", url: "https://example.com", parentGuid: "parent-b" })];

    const match = matchBookmark({ title: "Esempio", url: "https://example.com" }, server);

    expect(match?.guid).toBe("g3");
  });
});
