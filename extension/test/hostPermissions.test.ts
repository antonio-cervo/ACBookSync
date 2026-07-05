import { beforeEach, describe, expect, it, vi } from "vitest";
import browser from "webextension-polyfill";
import { hasHostPermission, originPatternFor, removeHostPermission, requestHostPermission } from "../src/permissions/hostPermissions";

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

  it("permette di forzare un protocollo diverso da quello dell'URL", () => {
    expect(originPatternFor("http://192.168.1.50:5580", "https:")).toBe("https://192.168.1.50/*");
  });
});

describe("richiesta/verifica permesso: entrambi gli schemi http e https", () => {
  beforeEach(() => {
    vi.mocked(browser.permissions.contains).mockClear();
    vi.mocked(browser.permissions.request).mockClear();
    vi.mocked(browser.permissions.remove).mockClear();
  });

  it("requestHostPermission chiede sia http che https per lo stesso host", async () => {
    await requestHostPermission("http://192.168.1.50:5580");

    expect(browser.permissions.request).toHaveBeenCalledWith({
      origins: ["http://192.168.1.50/*", "https://192.168.1.50/*"],
    });
  });

  it("hasHostPermission verifica sia http che https per lo stesso host", async () => {
    await hasHostPermission("http://192.168.1.50:5580");

    expect(browser.permissions.contains).toHaveBeenCalledWith({
      origins: ["http://192.168.1.50/*", "https://192.168.1.50/*"],
    });
  });

  it("removeHostPermission rimuove sia http che https per lo stesso host", async () => {
    await removeHostPermission("http://192.168.1.50:5580");

    expect(browser.permissions.remove).toHaveBeenCalledWith({
      origins: ["http://192.168.1.50/*", "https://192.168.1.50/*"],
    });
  });
});
