import { describe, expect, it } from "vitest";
import { emptyNodeChangeDto, type NodeChangeDto } from "../src/shared/types";
import { applyCandidateToQueue, purgeRemovedSubtree, settleAcknowledged } from "../src/sync/queueReducer";
import type { PendingChange } from "../src/storage/queueStore";

function change(partial: Partial<NodeChangeDto>): NodeChangeDto {
  return { ...emptyNodeChangeDto(partial.operation ?? "Update"), ...partial };
}

function pending(nativeId: string, dto: NodeChangeDto): PendingChange {
  return { nativeId, change: dto, enqueuedAt: 1, attempts: 0 };
}

function idSequence(): () => string {
  let n = 0;
  return () => `new-${++n}`;
}

describe("settleAcknowledged", () => {
  it("toglie l'item confermato se è identico a quello inviato", () => {
    const sent = pending("n1", change({ operation: "Move", clientChangeId: "m1", nodeGuid: "g1", parentGuid: "p2" }));
    const result = settleAcknowledged([sent], [{ sent, assignedGuid: null }], idSequence());
    expect(result).toEqual([]);
  });

  it("Move modificato mentre era in volo: resta, con un clientChangeId nuovo", () => {
    const sent = pending("n1", change({ operation: "Move", clientChangeId: "m1", nodeGuid: "g1", parentGuid: "p2" }));
    const queue = applyCandidateToQueue([sent], "n1", change({ operation: "Move", nodeGuid: "g1", parentGuid: "p3" }));
    expect(queue[0]?.change.clientChangeId).toBe("m1");

    const result = settleAcknowledged(queue, [{ sent, assignedGuid: null }], idSequence());

    expect(result).toHaveLength(1);
    expect(result[0]?.change.parentGuid).toBe("p3");
    expect(result[0]?.change.clientChangeId).toBe("new-1");
  });

  it("Create rinominata e spostata mentre era in volo: diventa Update + Move sul guid assegnato", () => {
    const sent = pending(
      "n1",
      change({ operation: "Create", clientChangeId: "c1", parentGuid: "p1", title: "A", url: "https://a", position: 1 }),
    );
    let queue = applyCandidateToQueue([sent], "n1", change({ operation: "Update", title: "B" }));
    queue = applyCandidateToQueue(queue, "n1", change({ operation: "Move", clientChangeId: "x", nodeGuid: null, parentGuid: "p2", position: 5 }));

    const result = settleAcknowledged(queue, [{ sent, assignedGuid: "g-new" }], idSequence());

    expect(result.map((item) => item.change.operation)).toEqual(["Update", "Move"]);
    expect(result[0]?.change).toMatchObject({ nodeGuid: "g-new", title: "B", clientChangeId: "new-1" });
    expect(result[1]?.change).toMatchObject({
      nodeGuid: "g-new",
      parentGuid: "p2",
      position: 5,
      clientKnownParentGuid: "p1",
      clientChangeId: "new-2",
    });
  });

  it("non tocca gli item aggiunti dopo l'invio", () => {
    const sent = pending("n1", change({ operation: "Update", clientChangeId: "u1", nodeGuid: "g1", title: "T" }));
    const other = pending("n2", change({ operation: "Update", clientChangeId: "u2", nodeGuid: "g2", title: "X" }));
    const result = settleAcknowledged([sent, other], [{ sent, assignedGuid: null }], idSequence());
    expect(result).toEqual([other]);
  });
});

describe("applyCandidateToQueue con nodi sconosciuti al server", () => {
  it("ignora Update e Move senza nodeGuid se non c'è una Create in coda", () => {
    const queue = [pending("n2", change({ operation: "Update", clientChangeId: "u2", nodeGuid: "g2" }))];
    expect(applyCandidateToQueue(queue, "n1", change({ operation: "Update", title: "T" }))).toEqual(queue);
    expect(applyCandidateToQueue(queue, "n1", change({ operation: "Move", parentGuid: "p" }))).toEqual(queue);
  });
});

describe("purgeRemovedSubtree", () => {
  it("toglie le modifiche dei nodi cancellati e le Create dentro il sottoalbero, ma tiene i Delete", () => {
    const queue = [
      pending("child", change({ operation: "Update", clientChangeId: "u", nodeGuid: "gc" })),
      pending("newInside", change({ operation: "Create", clientChangeId: "c", parentGuid: "g-folder" })),
      pending("folder", change({ operation: "Delete", clientChangeId: "d", nodeGuid: "g-folder" })),
      pending("elsewhere", change({ operation: "Create", clientChangeId: "c2", parentGuid: "g-other" })),
    ];

    const result = purgeRemovedSubtree(queue, new Set(["folder", "child", "newInside"]), new Set(["g-folder", "gc"]));

    expect(result.map((item) => item.nativeId)).toEqual(["folder", "elsewhere"]);
  });
});
