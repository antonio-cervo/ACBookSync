// Orchestratore del ciclo di sincronizzazione: lock, precondizioni, backoff, pull, push.
import { logger } from "../shared/logger";
import { getConfig, updateConfig } from "../storage/configStore";
import { releaseSyncLock, tryAcquireSyncLock } from "../storage/syncLock";
import { hasHostPermission } from "../permissions/hostPermissions";
import { ensureRootMappingsRegistered } from "../rootMapping/rootMapper";
import { applyChangeToNativeTree } from "./bookmarkApplier";
import { drainRetryQueue, reconcileUnmappedNodes } from "./localReconciler";
import { pullAndApply } from "./pullService";
import { flushQueue } from "./pushService";

/**
 * Giri massimi di "risolvi i tentativi + invia" per ciclo. Un sottoalbero mai arrivato sul
 * server si carica un livello per giro: i figli diventano inviabili solo quando il server
 * ha assegnato il guid alla cartella che li contiene. Il resto aspetta il ciclo successivo.
 */
const MAX_PUSH_ROUNDS = 8;

export type SyncTrigger = "startup" | "alarm" | "manual" | "event";

export async function runSyncCycle(trigger: SyncTrigger): Promise<void> {
  const config = await getConfig();

  // Finché il first-sync non è completato, il ciclo normale non deve girare: lo gestisce
  // interamente firstSyncEngine (che ha la sua stessa disciplina di lock).
  if (!config.firstSyncCompleted) {
    logger.info("First-sync non ancora completato: ciclo di sync normale saltato");
    return;
  }

  if (!config.serverUrl || !config.token) {
    await updateConfig({
      lastSync: { timestamp: Date.now(), outcome: "error", errorMessage: "URL server o token non configurati" },
    });
    return;
  }

  if (!(await hasHostPermission(config.serverUrl))) {
    await updateConfig({
      lastSync: {
        timestamp: Date.now(),
        outcome: "error",
        errorMessage: "Permesso host non concesso per il server configurato: ripeti il test di connessione",
      },
    });
    return;
  }

  if (trigger === "alarm" && config.consecutiveFailures > 0) {
    const waitMinutes = Math.min(30, 5 * 2 ** config.consecutiveFailures);
    const lastAttempt = config.lastSync.timestamp ?? 0;
    if (Date.now() - lastAttempt < waitMinutes * 60 * 1000) {
      logger.info(`Backoff attivo (${waitMinutes} min): ciclo di sync automatico saltato`);
      return;
    }
  }

  const acquired = await tryAcquireSyncLock();
  if (!acquired) {
    logger.info(`Un ciclo di sync è già in corso: trigger "${trigger}" ignorato`);
    return;
  }

  try {
    await ensureRootMappingsRegistered();
    await pullAndApply(config.serverUrl, config.token, applyChangeToNativeTree);
    await reconcileUnmappedNodes();

    for (let round = 0; round < MAX_PUSH_ROUNDS; round++) {
      const resolved = await drainRetryQueue();
      if (round > 0 && resolved === 0) {
        break;
      }
      await flushQueue(config.serverUrl, config.token);
    }

    await updateConfig({
      consecutiveFailures: 0,
      lastSync: { timestamp: Date.now(), outcome: "success", errorMessage: null },
    });
  } catch (error) {
    const message = error instanceof Error ? error.message : String(error);
    logger.error("Ciclo di sync fallito", message);
    await updateConfig({
      consecutiveFailures: config.consecutiveFailures + 1,
      lastSync: { timestamp: Date.now(), outcome: "error", errorMessage: message },
    });
  } finally {
    await releaseSyncLock();
  }
}
