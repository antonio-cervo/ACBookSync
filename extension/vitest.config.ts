import { fileURLToPath } from "node:url";
import { defineConfig } from "vitest/config";

export default defineConfig({
  test: {
    environment: "node",
    include: ["test/**/*.test.ts"],
  },
  resolve: {
    alias: {
      // Il pacchetto reale rifiuta di caricarsi fuori da un vero contesto di estensione.
      "webextension-polyfill": fileURLToPath(new URL("./test/mocks/webextensionPolyfillStub.ts", import.meta.url)),
    },
  },
});
