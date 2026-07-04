import { describe, expect, it } from "vitest";
import { foldChangelogToSnapshot } from "../src/sync/changelogFold";
import { emptyNodeChangeDto, type NodeChangeDto } from "../src/shared/types";

function change(partial: Partial<NodeChangeDto>): NodeChangeDto {
  return { ...emptyNodeChangeDto(partial.operation ?? "Update"), ...partial };
}

describe("changelogFold.foldChangelogToSnapshot", () => {
  it("Create -> Update -> Move sullo stesso nodeGuid produce un solo stato con i campi dell'ultima entry", () => {
    const guid = "11111111-1111-1111-1111-111111111111";
    const changes: NodeChangeDto[] = [
      change({ operation: "Create", nodeGuid: guid, parentGuid: "parent-a", nodeType: "Bookmark", title: "Originale", url: "https://a.example.com", position: 1 }),
      change({ operation: "Update", nodeGuid: guid, parentGuid: "parent-a", nodeType: "Bookmark", title: "Aggiornato", url: "https://a.example.com", position: 1 }),
      change({ operation: "Move", nodeGuid: guid, parentGuid: "parent-b", nodeType: "Bookmark", title: "Aggiornato", url: "https://a.example.com", position: 2 }),
    ];

    const snapshot = foldChangelogToSnapshot(changes);

    expect(snapshot.size).toBe(1);
    expect(snapshot.get(guid)).toEqual({
      guid,
      parentGuid: "parent-b",
      nodeType: "Bookmark",
      title: "Aggiornato",
      url: "https://a.example.com",
      position: 2,
    });
  });

  it("sequenza terminata in Delete (isDeleted=true): il nodo è assente dallo snapshot", () => {
    const guid = "22222222-2222-2222-2222-222222222222";
    const changes: NodeChangeDto[] = [
      change({ operation: "Create", nodeGuid: guid, parentGuid: "parent-a", nodeType: "Bookmark", title: "X", isDeleted: false }),
      change({ operation: "Delete", nodeGuid: guid, isDeleted: true }),
    ];

    const snapshot = foldChangelogToSnapshot(changes);

    expect(snapshot.has(guid)).toBe(false);
  });

  it("nodo mai toccato dopo la Create iniziale resta con i valori della Create", () => {
    const guid = "33333333-3333-3333-3333-333333333333";
    const changes: NodeChangeDto[] = [
      change({ operation: "Create", nodeGuid: guid, parentGuid: "parent-a", nodeType: "Folder", title: "Cartella", url: null, position: 5 }),
    ];

    const snapshot = foldChangelogToSnapshot(changes);

    expect(snapshot.get(guid)).toEqual({
      guid,
      parentGuid: "parent-a",
      nodeType: "Folder",
      title: "Cartella",
      url: null,
      position: 5,
    });
  });
});
