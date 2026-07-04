import { describe, expect, it } from "vitest";
import { applyCandidateToQueue } from "../src/sync/queueReducer";
import { emptyNodeChangeDto, type NodeChangeDto } from "../src/shared/types";
import type { PendingChange } from "../src/storage/queueStore";

function change(partial: Partial<NodeChangeDto>): NodeChangeDto {
  return { ...emptyNodeChangeDto(partial.operation ?? "Update"), ...partial };
}

function pending(nativeId: string, dto: NodeChangeDto, enqueuedAt = 1): PendingChange {
  return { nativeId, change: dto, enqueuedAt, attempts: 0 };
}

describe("queueReducer.applyCandidateToQueue", () => {
  it("Create seguita da Update: resta una sola Create con i campi aggiornati", () => {
    const createDto = change({ operation: "Create", clientChangeId: "c1", title: "Vecchio", url: "https://a.example.com" });
    const queue = [pending("n1", createDto)];

    const updateCandidate = change({ operation: "Update", title: "Nuovo" });
    const result = applyCandidateToQueue(queue, "n1", updateCandidate, 2);

    expect(result).toHaveLength(1);
    expect(result[0]?.change.operation).toBe("Create");
    expect(result[0]?.change.clientChangeId).toBe("c1");
    expect(result[0]?.change.title).toBe("Nuovo");
    expect(result[0]?.change.url).toBe("https://a.example.com");
  });

  it("Create seguita da Delete: si annullano, coda vuota per quel nodo", () => {
    const createDto = change({ operation: "Create", clientChangeId: "c1" });
    const queue = [pending("n1", createDto)];

    const deleteCandidate = change({ operation: "Delete" });
    const result = applyCandidateToQueue(queue, "n1", deleteCandidate, 2);

    expect(result).toHaveLength(0);
  });

  it("Move seguita da un secondo Move: un solo Move finale, clientKnownParentGuid preservato dal primo", () => {
    const firstMove = change({
      operation: "Move",
      clientChangeId: "m1",
      nodeGuid: "guid-1",
      parentGuid: "parent-b",
      clientKnownParentGuid: "parent-a",
      position: 10,
    });
    const queue = [pending("n1", firstMove)];

    const secondMove = change({
      operation: "Move",
      nodeGuid: "guid-1",
      parentGuid: "parent-c",
      clientKnownParentGuid: "parent-b", // stato intermedio: NON deve vincere
      position: 20,
    });
    const result = applyCandidateToQueue(queue, "n1", secondMove, 3);

    expect(result).toHaveLength(1);
    expect(result[0]?.change.clientChangeId).toBe("m1");
    expect(result[0]?.change.parentGuid).toBe("parent-c");
    expect(result[0]?.change.position).toBe(20);
    expect(result[0]?.change.clientKnownParentGuid).toBe("parent-a");
  });

  it("Update su un nodo diverso non interferisce con le entry esistenti", () => {
    const existing = change({ operation: "Update", clientChangeId: "u1", nodeGuid: "guid-1", title: "Nodo 1" });
    const queue = [pending("n1", existing)];

    const candidate = change({ operation: "Update", nodeGuid: "guid-2", title: "Nodo 2" });
    const result = applyCandidateToQueue(queue, "n2", candidate, 2);

    expect(result).toHaveLength(2);
    const n1Item = result.find((item) => item.nativeId === "n1");
    const n2Item = result.find((item) => item.nativeId === "n2");
    expect(n1Item?.change.title).toBe("Nodo 1");
    expect(n2Item?.change.title).toBe("Nodo 2");
  });
});
