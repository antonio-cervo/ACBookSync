// Gestione del permesso host a runtime per l'URL del server configurato dall'utente.
// Niente host_permissions statico nel manifest: la richiesta avviene quando l'utente
// salva l'URL nella pagina opzioni, tramite browser.permissions.request. Un host permission
// concesso a runtime fa sì che le fetch dal contesto privilegiato dell'estensione (background/
// options) bypassino l'enforcement CORS del browser, indipendentemente dagli header del server.
import browser from "webextension-polyfill";

/**
 * PURA: calcola il match pattern (es. "http://localhost/*") da un URL server e un protocollo
 * specifico. La porta viene SEMPRE omessa: Firefox ha un bug noto (Bugzilla #1362809, #1468162)
 * per cui i match pattern con porta esplicita (es. "http://localhost:5299/*") vengono accettati
 * da permissions.request/contains ma non vengono mai applicati dal motore di matching interno —
 * il permesso risulta "concesso" ma il bypass CORS non scatta mai su nessuna richiesta reale.
 * Omettere la porta (pattern valido su tutte le porte dell'host) è il workaround noto ed è
 * innocuo per un uso self-hosted/personale come questo.
 */
export function originPatternFor(serverUrl: string, protocol?: string): string {
  const url = new URL(serverUrl);
  return `${protocol ?? url.protocol}//${url.hostname}/*`;
}

/**
 * Richiede/verifica il permesso su ENTRAMBI gli schemi (http e https) dello stesso host, non solo
 * quello indicato nell'URL configurato: Firefox può riscrivere silenziosamente una richiesta da
 * http a https per un dato host (HSTS memorizzato in precedenza, o un comportamento simile),
 * indipendentemente da "HTTPS-Only Mode" e dalle sue eccezioni per-sito — che nella pratica
 * osservata non si applicano alle fetch fatte dal background script dell'estensione. Se il
 * permesso concesso coprisse solo lo schema scritto dall'utente, una richiesta poi realmente
 * fatta sull'altro schema perderebbe il bypass CORS e fallirebbe come "Server irraggiungibile".
 */
function originPatternsFor(serverUrl: string): string[] {
  return [originPatternFor(serverUrl, "http:"), originPatternFor(serverUrl, "https:")];
}

export async function hasHostPermission(serverUrl: string): Promise<boolean> {
  return browser.permissions.contains({ origins: originPatternsFor(serverUrl) });
}

/** Mostra il prompt nativo del browser se il permesso non è già stato concesso. */
export async function requestHostPermission(serverUrl: string): Promise<boolean> {
  return browser.permissions.request({ origins: originPatternsFor(serverUrl) });
}

export async function removeHostPermission(serverUrl: string): Promise<boolean> {
  return browser.permissions.remove({ origins: originPatternsFor(serverUrl) });
}
