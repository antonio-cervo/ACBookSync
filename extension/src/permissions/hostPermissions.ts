// Gestione del permesso host a runtime per l'URL del server configurato dall'utente.
// Niente host_permissions statico nel manifest: la richiesta avviene quando l'utente
// salva l'URL nella pagina opzioni, tramite browser.permissions.request. Un host permission
// concesso a runtime fa sì che le fetch dal contesto privilegiato dell'estensione (background/
// options) bypassino l'enforcement CORS del browser, indipendentemente dagli header del server.
import browser from "webextension-polyfill";

/** PURA: calcola il pattern di origin (es. "https://booksync.miodominio.it/*") da un URL server. */
export function originPatternFor(serverUrl: string): string {
  const url = new URL(serverUrl);
  return `${url.origin}/*`;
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
