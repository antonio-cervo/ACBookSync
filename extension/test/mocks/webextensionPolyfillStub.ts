// Stub di webextension-polyfill per i test vitest: il pacchetto reale rifiuta di caricarsi
// fuori da un vero contesto di estensione browser. Fornisce uno storage.local funzionante
// in memoria (utile per testare gli store) e no-op/vi.fn() per il resto delle API.
import { vi } from "vitest";

interface StorageArea {
  get(keys?: string | string[] | null): Promise<Record<string, unknown>>;
  set(items: Record<string, unknown>): Promise<void>;
  remove(keys: string | string[]): Promise<void>;
  clear(): Promise<void>;
}

function createInMemoryStorageArea(): StorageArea {
  let store: Record<string, unknown> = {};
  return {
    async get(keys) {
      if (keys == null) {
        return { ...store };
      }
      const keyList = Array.isArray(keys) ? keys : [keys];
      const result: Record<string, unknown> = {};
      for (const key of keyList) {
        if (key in store) {
          result[key] = store[key];
        }
      }
      return result;
    },
    async set(items) {
      store = { ...store, ...items };
    },
    async remove(keys) {
      const keyList = Array.isArray(keys) ? keys : [keys];
      for (const key of keyList) {
        delete store[key];
      }
    },
    async clear() {
      store = {};
    },
  };
}

const browserStub = {
  storage: { local: createInMemoryStorageArea() },
  bookmarks: {
    getTree: vi.fn(async () => []),
    create: vi.fn(),
    update: vi.fn(),
    move: vi.fn(),
    remove: vi.fn(),
    removeTree: vi.fn(),
    getChildren: vi.fn(async () => []),
    onCreated: { addListener: vi.fn() },
    onChanged: { addListener: vi.fn() },
    onMoved: { addListener: vi.fn() },
    onRemoved: { addListener: vi.fn() },
  },
  permissions: {
    contains: vi.fn(async () => true),
    request: vi.fn(async () => true),
    remove: vi.fn(async () => true),
  },
  alarms: {
    create: vi.fn(),
    clear: vi.fn(),
    onAlarm: { addListener: vi.fn() },
  },
  runtime: {
    onInstalled: { addListener: vi.fn() },
    onStartup: { addListener: vi.fn() },
    sendMessage: vi.fn(),
    onMessage: { addListener: vi.fn() },
  },
};

export default browserStub;
