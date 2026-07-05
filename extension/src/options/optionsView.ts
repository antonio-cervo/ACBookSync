// Binding DOM della pagina opzioni: solo lettura/scrittura di elementi HTML, nessuna
// chiamata a browser.*/fetch — la logica vive in options.ts, separata per testabilità.

export function getElements() {
  return {
    serverUrl: document.getElementById("server-url") as HTMLInputElement,
    token: document.getElementById("token") as HTMLInputElement,
    testConnectionButton: document.getElementById("test-connection") as HTMLButtonElement,
    connectionStatus: document.getElementById("connection-status") as HTMLDivElement,
    deviceName: document.getElementById("device-name") as HTMLInputElement,
    pollInterval: document.getElementById("poll-interval") as HTMLInputElement,
    syncNowButton: document.getElementById("sync-now") as HTMLButtonElement,
    syncStatus: document.getElementById("sync-status") as HTMLDivElement,
    firstSyncChoiceRadios: Array.from(
      document.querySelectorAll('input[name="first-sync-choice"]'),
    ) as HTMLInputElement[],
    overwriteWarning: document.getElementById("overwrite-warning") as HTMLDivElement,
    overwriteConfirm: document.getElementById("overwrite-confirm") as HTMLInputElement,
    alreadySyncedWarning: document.getElementById("already-synced-warning") as HTMLDivElement,
    alreadySyncedConfirm: document.getElementById("already-synced-confirm") as HTMLInputElement,
    firstSyncProceedButton: document.getElementById("first-sync-proceed") as HTMLButtonElement,
    firstSyncStatus: document.getElementById("first-sync-status") as HTMLDivElement,
  };
}

export type OptionsElements = ReturnType<typeof getElements>;

export function showStatus(el: HTMLElement, message: string, kind: "ok" | "error" | "" = ""): void {
  el.textContent = message;
  el.className = kind ? `status ${kind}` : "status";
}

export function formatLastSync(timestamp: number | null, outcome: string, errorMessage: string | null): string {
  if (!timestamp) {
    return "Nessuna sincronizzazione effettuata finora.";
  }

  const when = new Date(timestamp).toLocaleString("it-IT");
  if (outcome === "success") {
    return `Ultimo sync riuscito: ${when}`;
  }
  return `Ultimo sync fallito (${when}): ${errorMessage ?? "errore sconosciuto"}`;
}

export function getSelectedFirstSyncChoice(elements: OptionsElements): string | null {
  return elements.firstSyncChoiceRadios.find((radio) => radio.checked)?.value ?? null;
}

export function updateFirstSyncProceedState(elements: OptionsElements, alreadySynced: boolean): void {
  const choice = getSelectedFirstSyncChoice(elements);
  const isOverwrite = choice === "overwrite-local";

  elements.overwriteWarning.classList.toggle("hidden", !isOverwrite);
  elements.alreadySyncedWarning.classList.toggle("hidden", !alreadySynced);

  const overwriteOk = !isOverwrite || elements.overwriteConfirm.checked;
  const alreadySyncedOk = !alreadySynced || elements.alreadySyncedConfirm.checked;

  elements.firstSyncProceedButton.disabled = !(choice !== null && overwriteOk && alreadySyncedOk);
}
