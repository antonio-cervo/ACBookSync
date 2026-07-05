// Gestione del permesso host a runtime per l'URL del server configurato dall'utente.
// Niente host_permissions statico nel manifest: la richiesta avviene quando l'utente
// salva l'URL nella pagina opzioni, tramite browser.permissions.request. Un host permission
// concesso a runtime fa sì che le fetch dal contesto privilegiato dell'estensione (background/
// options) bypassino l'enforcement CORS del browser, indipendentemente dagli header del server.
import browser from "webextension-polyfill";

/**
 * PURA: calcola il match pattern (es. "http://localhost/*") da un URL server.
 * La porta viene SEMPRE omessa: Firefox ha un bug noto (Bugzilla #1362809, #1468162) per cui i
 * match pattern con porta esplicita (es. "http://localhost:5299/*") vengono accettati da
 * permissions.request/contains ma non vengono mai applicati dal motore di matching interno —
 * il permesso risulta "concesso" ma il bypass CORS non scatta mai su nessuna richiesta reale.
 * Omettere la porta (pattern valido su tutte le porte dell'host) è il workaround noto ed è
 * innocuo per un uso self-hosted/personale come questo.
 */
export function originPatternFor(serverUrl: string): string {
  const url = new URL(serverUrl);
  return `${url.protocol}//${url.hostname}/*`;
}

export async function hasHostPermission(serverUrl: string): Promise<boolean> {
  return browser.permissions.contains({ origins: [originPatternFor(serverUrl)] });
}

/** Mostra il prompt nativo del browser se il permesso non è già stato concesso. */
export async function requestHostPermission(serverUrl: string): Promise<boolean> {
  return browser.permissions.request({ origins: [originPatternFor(serverUrl)] });
}

export async function removeHostPermission(serverUrl: string): Promise<boolean> {
  return browser.permissions.remove({ origins: [originPatternFor(serverUrl)] });
}
