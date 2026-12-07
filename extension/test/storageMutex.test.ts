import { describe, expect, it } from "vitest";
import { withStorageLock } from "../src/storage/storageMutex";
import { enqueueChange, getQueue, clearQueue } from "../src/storage/queueStore";
import { emptyNodeChangeDto } from "../src/shared/types";

describe("withStorageLock", () => {
  it("esegue le operazioni una alla volta, nell'ordine di arrivo", async () => {
    const log: string[] = [];
    const slow = withStorageLock(async () => {
      log.push("a-start");
      await new Promise((resolve) => setTimeout(resolve, 20));
      log.push("a-end");
    });
    const fast = withStorageLock(async () => {
      log.push("b");
    });
    await Promise.all([slow, fast]);
    expect(log).toEqual(["a-start", "a-end", "b"]);
  });

  it("un errore non blocca le operazioni successive", async () => {
    await expect(withStorageLock(async () => Promise.reject(new Error("boom")))).rejects.toThrow("boom");
    await expect(withStorageLock(async () => 42)).resolves.toBe(42);
  });

  it("enqueueChange concorrenti non si cancellano a vicenda", async () => {
    await clearQueue();
    await Promise.all(
      Array.from({ length: 20 }, (_, i) =>
        enqueueChange(`n${i}`, { ...emptyNodeChangeDto("Update"), clientChangeId: `u${i}`, nodeGuid: `g${i}`, title: "T" }),
      ),
    );
    expect(await getQueue()).toHaveLength(20);
  });
});
