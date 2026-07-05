// Entry del service worker: registra tutti i listener, nessuna logica propria.
import browser from "webextension-polyfill";
import type { ExtensionMessage } from "../shared/messages";
import { testConnection } from "../shared/apiClient";
import { runSyncCycle } from "../sync/syncEngine";
import { startFirstSync } from "../firstSync/firstSyncEngine";
import { registerAlarmListener } from "./alarms";
import { registerBookmarkEventListeners } from "./bookmarkEvents";
import { registerLifecycleListeners } from "./lifecycle";

registerLifecycleListeners();
registerAlarmListener();
registerBookmarkEventListeners();

browser.runtime.onMessage.addListener((message: unknown) => {
  const typedMessage = message as ExtensionMessage;

  switch (typedMessage.type) {
    case "RUN_SYNC_NOW":
      void runSyncCycle("manual");
      return;
    case "START_FIRST_SYNC":
      void startFirstSync(typedMessage.choice);
      return;
    case "TEST_CONNECTION":
      return testConnection(typedMessage.serverUrl, typedMessage.token);
  }
});
