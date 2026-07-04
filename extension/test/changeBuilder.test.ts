import { describe, expect, it } from "vitest";
import { buildCreateChange, buildMoveChange, buildUpdateChange, buildDeleteChange } from "../src/sync/changeBuilder";
import type { MappingTable } from "../src/storage/mappingStore";

const baseMapping: MappingTable = {
  toolbarNative: {
    guid: "toolbar-guid",
    nodeType: "Folder",
    isRoot: true,
    lastKnownParentGuid: null,
    lastKnownPosition: 0,
    lastKnownTitle: "Barra dei preferiti",
    lastKnownUrl: null,
  },
  folderNative: {
    guid: "folder-guid",
    nodeType: "Folder",
    isRoot: false,
    lastKnownParentGuid: "toolbar-guid",
    lastKnownPosition: 65536,
    lastKnownTitle: "Cartella",
    lastKnownUrl: null,
  },
};

describe("changeBuilder", () => {
  it("buildCreateChange: parent mappato produce un Create corretto", () => {
    const dto = buildCreateChange(
      { nativeId: "bm1", parentNativeId: "toolbarNative", title: "Esempio", url: "https://example.com", position: 65536 },
      baseMapping,
      "cc-1",
    );

    expect(dto).not.toBeNull();
    expect(dto?.operation).toBe("Create");
    expect(dto?.parentGuid).toBe("toolbar-guid");
    expect(dto?.nodeType).toBe("Bookmark");
    expect(dto?.clientProvisionalId).toBe("bm1");
  });

  it("buildCreateChange: parent non ancora mappato ritorna null (retry al prossimo giro)", () => {
    const dto = buildCreateChange(
      { nativeId: "bm1", parentNativeId: "cartella-non-sincronizzata", title: "Esempio", position: 65536 },
      baseMapping,
      "cc-1",
    );

    expect(dto).toBeNull();
  });

  it("buildCreateChange: nodeType Folder quando url è assente", () => {
    const dto = buildCreateChange(
      { nativeId: "f1", parentNativeId: "toolbarNative", title: "Nuova cartella", position: 65536 },
      baseMapping,
      "cc-2",
    );

    expect(dto?.nodeType).toBe("Folder");
    expect(dto?.url).toBeNull();
  });

  it("buildMoveChange: mapping con vecchio e nuovo parent noti produce Move corretto", () => {
    const mapping: MappingTable = {
      ...baseMapping,
      bookmarkNative: {
        guid: "bookmark-guid",
        nodeType: "Bookmark",
        isRoot: false,
        lastKnownParentGuid: "toolbar-guid",
        lastKnownPosition: 65536,
        lastKnownTitle: "Esempio",
        lastKnownUrl: "https://example.com",
      },
    };

    const dto = buildMoveChange(
      { nativeId: "bookmarkNative", newParentNativeId: "folderNative", position: 131072 },
      mapping,
      "cc-3",
    );

    expect(dto?.operation).toBe("Move");
    expect(dto?.nodeGuid).toBe("bookmark-guid");
    expect(dto?.parentGuid).toBe("folder-guid");
    expect(dto?.clientKnownParentGuid).toBe("toolbar-guid");
    expect(dto?.position).toBe(131072);
  });

  it("evento su un nativeId marcato isRoot: nessun NodeChangeDto prodotto", () => {
    expect(buildUpdateChange({ nativeId: "toolbarNative", title: "Rinominata" }, baseMapping, "cc-4")).toBeNull();
    expect(buildDeleteChange({ nativeId: "toolbarNative" }, baseMapping, "cc-5")).toBeNull();
    expect(
      buildMoveChange({ nativeId: "toolbarNative", newParentNativeId: "folderNative", position: 1 }, baseMapping, "cc-6"),
    ).toBeNull();
  });
});
