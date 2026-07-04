// Entry della pagina opzioni: orchestrazione (storage, apiClient, messaggi al background).
// Il rendering/binding DOM vive separatamente in optionsView.ts.
import browser from "webextension-polyfill";
import { ApiClientError, checkHealth, pullChanges } from "../shared/apiClient";
import type { ExtensionMessage } from "../shared/messages";
import { recreatePollAlarm } from "../background/alarms";
import { getConfig, updateConfig, type ConfigState } from "../storage/configStore";
import { getFirstSyncState, type FirstSyncChoice, type FirstSyncState } from "../storage/firstSyncStateStore";
import { STORAGE_KEYS } from "../storage/keys";
import { hasHostPermission, requestHostPermission } from "../permissions/hostPermissions";
import {
  formatLastSync,
  getElements,
  getSelectedFirstSyncChoice,
  setFirstSyncSectionVisible,
  showStatus,
  updateFirstSyncProceedState,
  type OptionsElements,
} from "./optionsView";

let elements: OptionsElements;
let firstSyncPollTimer: ReturnType<typeof setInterval> | undefined;

function renderSyncStatus(config: ConfigState): void {
  const kind = config.lastSync.outcome === "success" ? "ok" : config.lastSync.outcome === "error" ? "error" : "";
  showStatus(elements.syncStatus, formatLastSync(config.lastSync.timestamp, config.lastSync.outcome, config.lastSync.errorMessage), kind);
  elements.syncNowButton.disabled = false;
}

function renderFirstSyncStatus(state: FirstSyncState): void {
  if (state.status === "running") {
    showStatus(elements.firstSyncStatus, "First-sync in corso...", "");
    startFirstSyncPolling();
  } else {
    stopFirstSyncPolling();
    if (state.status === "failed") {
      showStatus(elements.firstSyncStatus, `First-sync non completato: ${state.lastError ?? "errore sconosciuto"}. Riprova.`, "error");
      elements.firstSyncProceedButton.disabled = false;
    } else if (state.status === "completed") {
      showStatus(elements.firstSyncStatus, "First-sync completato.", "ok");
    } else {
      showStatus(elements.firstSyncStatus, "", "");
    }
  }
}

function startFirstSyncPolling(): void {
  if (firstSyncPollTimer) {
    return;
  }
  firstSyncPollTimer = setInterval(() => {
    void getFirstSyncState().then(renderFirstSyncStatus);
  }, 1500);
}

function stopFirstSyncPolling(): void {
  if (firstSyncPollTimer) {
    clearInterval(firstSyncPollTimer);
    firstSyncPollTimer = undefined;
  }
}

async function loadInitialState(): Promise<void> {
  const config = await getConfig();

  elements.serverUrl.value = config.serverUrl ?? "";
  elements.token.value = config.token ?? "";
  elements.deviceName.value = config.deviceName;
  elements.pollInterval.value = String(config.pollIntervalMinutes);

  renderSyncStatus(config);
  setFirstSyncSectionVisible(elements, !config.firstSyncCompleted);

  const firstSyncState = await getFirstSyncState();
  renderFirstSyncStatus(firstSyncState);
}

async function handleTestConnection(): Promise<void> {
  const serverUrl = elements.serverUrl.value.trim();
  const token = elements.token.value.trim();

  if (!serverUrl) {
    showStatus(elements.connectionStatus, "Inserisci l'URL del server", "error");
    return;
  }

  showStatus(elements.connectionStatus, "Verifica in corso...", "");

  // Il permesso host va richiesto PRIMA di qualunque fetch: senza, il browser applica
  // il CORS normale e blocca la richiesta anche se il server è perfettamente raggiungibile,
  // mascherando l'errore reale dietro un fuorviante "server irraggiungibile".
  if (!(await hasHostPermission(serverUrl))) {
    const granted = await requestHostPermission(serverUrl);
    if (!granted) {
      showStatus(elements.connectionStatus, "Permesso host necessario non concesso", "error");
      return;
    }
  }

  try {
    await checkHealth(serverUrl);
  } catch {
    showStatus(elements.connectionStatus, "Server irraggiungibile: controlla l'URL", "error");
    return;
  }

  if (!token) {
    showStatus(elements.connectionStatus, "Server raggiungibile. Inserisci un token per completare il test", "error");
    return;
  }

  try {
    await pullChanges(serverUrl, token, 0, 1);
  } catch (error) {
    if (error instanceof ApiClientError && error.kind === "unauthorized") {
      showStatus(elements.connectionStatus, "Token non valido o revocato", "error");
    } else {
      showStatus(elements.connectionStatus, "Errore di connessione al server", "error");
    }
    return;
  }

  showStatus(elements.connectionStatus, "Connesso", "ok");
  await updateConfig({ serverUrl, token });
}

async function handleSaveDeviceName(): Promise<void> {
  await updateConfig({ deviceName: elements.deviceName.value.trim() });
}

async function handleSavePollInterval(): Promise<void> {
  const minutes = Math.max(1, Number(elements.pollInterval.value) || 5);
  elements.pollInterval.value = String(minutes);
  await updateConfig({ pollIntervalMinutes: minutes });
  await recreatePollAlarm(minutes);
}

async function handleSyncNow(): Promise<void> {
  elements.syncNowButton.disabled = true;
  const message: ExtensionMessage = { type: "RUN_SYNC_NOW" };
  await browser.runtime.sendMessage(message);
}

async function handleFirstSyncProceed(): Promise<void> {
  const choice = getSelectedFirstSyncChoice(elements) as FirstSyncChoice | null;
  if (!choice) {
    return;
  }

  elements.firstSyncProceedButton.disabled = true;
  showStatus(elements.firstSyncStatus, "First-sync avviato...", "");
  startFirstSyncPolling();

  const message: ExtensionMessage = { type: "START_FIRST_SYNC", choice };
  await browser.runtime.sendMessage(message);
}

function attachEventListeners(): void {
  elements.testConnectionButton.addEventListener("click", () => void handleTestConnection());
  elements.deviceName.addEventListener("change", () => void handleSaveDeviceName());
  elements.pollInterval.addEventListener("change", () => void handleSavePollInterval());
  elements.syncNowButton.addEventListener("click", () => void handleSyncNow());
  elements.firstSyncProceedButton.addEventListener("click", () => void handleFirstSyncProceed());

  for (const radio of elements.firstSyncChoiceRadios) {
    radio.addEventListener("change", () => updateFirstSyncProceedState(elements));
  }
  elements.overwriteConfirm.addEventListener("change", () => updateFirstSyncProceedState(elements));
}

function registerStorageListener(): void {
  browser.storage.onChanged.addListener((changes, areaName) => {
    if (areaName !== "local") {
      return;
    }

    const configChange = changes[STORAGE_KEYS.config];
    if (configChange?.newValue) {
      const newConfig = configChange.newValue as ConfigState;
      renderSyncStatus(newConfig);
      setFirstSyncSectionVisible(elements, !newConfig.firstSyncCompleted);
    }

    const firstSyncChange = changes[STORAGE_KEYS.firstSyncState];
    if (firstSyncChange?.newValue) {
      renderFirstSyncStatus(firstSyncChange.newValue as FirstSyncState);
    }
  });
}

async function main(): Promise<void> {
  elements = getElements();
  attachEventListeners();
  await loadInitialState();
  registerStorageListener();
}

void main();
