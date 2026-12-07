import { describe, expect, it } from "vitest";
import { findUnmappedNodes, REJECTED_COOLDOWN_MS, UNMAPPED_GRACE_MS, type ScanNode } from "../src/sync/unmappedScan";
import { findDuplicateGuidMappings, type MappingEntry, type MappingTable } from "../src/storage/mappingStore";

function entry(guid: string, parent: string | null = "root-guid"): MappingEntry {
  return {
    guid,
    nodeType: "Bookmark",
    isRoot: parent === null,
    lastKnownParentGuid: parent,
    lastKnownPosition: 0,
    lastKnownTitle: "",
    lastKnownUrl: null,
  };
}

const NOW = 10_000_000;

function tree(): ScanNode[] {
  return [
    {
      id: "1",
      title: "Barra",
      children: [
        { id: "10", title: "mappato", url: "https://a", dateAdded: 0 },
        {
          id: "11",
          title: "cartella non mappata",
          dateAdded: 0,
          children: [{ id: "12", title: "figlio", url: "https://b", dateAdded: 0 }],
        },
        { id: "13", title: "appena creato", url: "https://c", dateAdded: NOW - UNMAPPED_GRACE_MS + 1 },
        { id: "14", title: "gestito", url: "https://d", dateAdded: 0, unmodifiable: "managed" },
        { id: "15", title: "in coda", url: "https://e", dateAdded: 0 },
        { id: "16", title: "rifiutato", url: "https://f", dateAdded: 0 },
      ],
    },
    { id: "99", title: "radice non sincronizzata", children: [{ id: "100", title: "x", dateAdded: 0 }] },
  ];
}

describe("findUnmappedNodes", () => {
  const mapping: MappingTable = { "1": entry("root-guid", null), "10": entry("g10") };

  it("trova i nodi non mappati (genitori prima dei figli) e salta quelli in lavorazione, recenti, gestiti o rifiutati", () => {
    const result = findUnmappedNodes(tree(), mapping, new Set(["15"]), { "16": NOW - 1000 }, NOW);
    expect(result).toEqual(["11", "12"]);
  });

  it("riprova una Create rifiutata dopo il periodo di attesa", () => {
    const result = findUnmappedNodes(tree(), mapping, new Set(["15"]), { "16": NOW - REJECTED_COOLDOWN_MS }, NOW);
    expect(result).toContain("16");
  });
});

describe("findDuplicateGuidMappings", () => {
  it("tiene il primo nodo per id e scollega gli altri con lo stesso guid", () => {
    const mapping: MappingTable = { "20": entry("g"), "7": entry("g"), "9": entry("h"), "30": entry("g") };
    expect(findDuplicateGuidMappings(mapping)).toEqual(["20", "30"]);
  });
});
