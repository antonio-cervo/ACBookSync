import { describe, expect, it } from "vitest";
import { originPatternFor } from "../src/permissions/hostPermissions";

describe("originPatternFor", () => {
  it("omette la porta dal pattern (bug Firefox #1362809: i match pattern con porta non vengono mai applicati)", () => {
    expect(originPatternFor("http://localhost:5299")).toBe("http://localhost/*");
  });

  it("funziona anche senza porta esplicita nell'URL", () => {
    expect(originPatternFor("https://booksync.miodominio.it")).toBe("https://booksync.miodominio.it/*");
  });

  it("ignora eventuale path nell'URL server, usa solo host/protocollo", () => {
    expect(originPatternFor("https://booksync.miodominio.it:8443/base/path")).toBe("https://booksync.miodominio.it/*");
  });
});
