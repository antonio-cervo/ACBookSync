// Entry della pagina opzioni: orchestrazione (storage, apiClient, messaggi al background).
// Il rendering/binding DOM vive separatamente in optionsView.ts.
import browser from "webextension-polyfill";
import type { TestConnectionResult } from "../shared/apiClient";
import type { ExtensionMessage } from "../shared/messages";
import { recreatePollAlarm } from "../background/alarms";
import { getConfig, updateConfig, type ConfigState } from "../storage/configStore";
import { getFirstSyncState, type FirstSyncChoice, type FirstSyncState } from "../storage/firstSyncStateStore";
import { STORAGE_KEYS } from "../storage/keys";
import { requestHostPermission } from "../permissions/hostPermissions";
import {
  formatLastSync,
  getElements,
  getSelectedFirstSyncChoice,
  showStatus,
  updateFirstSyncProceedState,
  type OptionsElements,
} from "./optionsView";

let elements: OptionsElements;
let firstSyncPollTimer: ReturnType<typeof setInterval> | undefined;
// Tracciato qui (non solo letto al bisogno) perché serve sia al load iniziale sia ai listener
// dei radio/checkbox, che non hanno altrimenti accesso alla config corrente.
let firstSyncAlreadyCompleted = false;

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
      // Richiede una conferma esplicita fresca per un'eventuale prossima riesecuzione manuale.
      elements.overwriteConfirm.checked = false;
      elements.alreadySyncedConfirm.checked = false;
      updateFirstSyncProceedState(elements, firstSyncAlreadyCompleted);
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
  firstSyncAlreadyCompleted = config.firstSyncCompleted;
  updateFirstSyncProceedState(elements, firstSyncAlreadyCompleted);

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

  // browser.permissions.request() va chiamato come PRIMA cosa asincrona nell'handler di click,
  // prima di qualunque altro await: Firefox è più rigido di Chrome e revoca la "user activation"
  // dell'evento non appena si attraversa un await precedente, facendo fallire la richiesta con
  // "permissions.request may only be called from a user input handler". Chiamarlo sempre (anche
  // se il permesso è già concesso) è sicuro: in quel caso si risolve subito senza mostrare prompt.
  const granted = await requestHostPermission(serverUrl);
  if (!granted) {
    showStatus(elements.connectionStatus, "Permesso host necessario non concesso", "error");
    return;
  }

  showStatus(elements.connectionStatus, "Verifica in corso...", "");

  // Il controllo vero e proprio (fetch verso il server) gira sempre nel background: è l'unico
  // contesto in cui il permesso host appena concesso garantisce il bypass CORS in modo affidabile
  // su entrambi i browser (vedi commento su apiClient.testConnection).
  const message: ExtensionMessage = { type: "TEST_CONNECTION", serverUrl, token };
  const result = (await browser.runtime.sendMessage(message)) as TestConnectionResult;

  switch (result.outcome) {
    case "unreachable":
      showStatus(elements.connectionStatus, "Server irraggiungibile: controlla l'URL", "error");
      return;
    case "no-token":
      showStatus(elements.connectionStatus, "Server raggiungibile. Inserisci un token per completare il test", "error");
      return;
    case "unauthorized":
      showStatus(elements.connectionStatus, "Token non valido o revocato", "error");
      return;
    case "error":
      showStatus(elements.connectionStatus, "Errore di connessione al server", "error");
      return;
    case "connected":
      showStatus(elements.connectionStatus, "Connesso", "ok");
      await updateConfig({ serverUrl, token });
      return;
  }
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
    radio.addEventListener("change", () => updateFirstSyncProceedState(elements, firstSyncAlreadyCompleted));
  }
  elements.overwriteConfirm.addEventListener("change", () => updateFirstSyncProceedState(elements, firstSyncAlreadyCompleted));
  elements.alreadySyncedConfirm.addEventListener("change", () => updateFirstSyncProceedState(elements, firstSyncAlreadyCompleted));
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
      firstSyncAlreadyCompleted = newConfig.firstSyncCompleted;
      updateFirstSyncProceedState(elements, firstSyncAlreadyCompleted);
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
