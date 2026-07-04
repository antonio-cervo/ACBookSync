// Inizializzazione a onInstalled/onStartup: registra le radici canoniche, (ri)crea l'alarm
// di polling con l'intervallo configurato, ed esegue un sync di avvio se il first-sync è
// già stato completato in passato.
import browser from "webextension-polyfill";
import { getConfig } from "../storage/configStore";
import { ensureRootMappingsRegistered } from "../rootMapping/rootMapper";
import { runSyncCycle } from "../sync/syncEngine";
import { recreatePollAlarm } from "./alarms";

async function initialize(): Promise<void> {
  await ensureRootMappingsRegistered();

  const config = await getConfig();
  await recreatePollAlarm(config.pollIntervalMinutes);

  if (config.firstSyncCompleted) {
    void runSyncCycle("startup");
  }
}

export function registerLifecycleListeners(): void {
  browser.runtime.onInstalled.addListener(() => {
    void initialize();
  });
  browser.runtime.onStartup.addListener(() => {
    void initialize();
  });
}
