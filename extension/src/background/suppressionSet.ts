// Set in memoria (deliberatamente NON persistito) degli id nativi le cui modifiche sono
// "in applicazione dal server": gli handler di bookmarks.on* devono ignorarli per non
// rimandare al server le modifiche appena ricevute, creando un loop infinito.
// Non persistito perché la sua unica funzione è coprire la finestra sincrona tra
// "l'estensione applica una modifica" e "l'evento nativo corrispondente scatta".
import { logger } from "../shared/logger";

const suppressed = new Map<string, ReturnType<typeof setTimeout>>();
const SUPPRESS_TIMEOUT_MS = 8000;

/** Registra un nativeId come soppresso, con timeout di sicurezza. */
export function suppress(nativeId: string): void {
  const existing = suppressed.get(nativeId);
  if (existing !== undefined) {
    clearTimeout(existing);
  }

  const timeout = setTimeout(() => {
    if (suppressed.delete(nativeId)) {
      logger.warn(`Timeout di soppressione scaduto per ${nativeId}: nessun evento nativo ricevuto in tempo`);
    }
  }, SUPPRESS_TIMEOUT_MS);

  suppressed.set(nativeId, timeout);
}

/** One-shot: se nativeId è soppresso lo consuma (rimuove) e ritorna true; altrimenti false. */
export function consume(nativeId: string): boolean {
  const timeout = suppressed.get(nativeId);
  if (timeout === undefined) {
    return false;
  }
  clearTimeout(timeout);
  suppressed.delete(nativeId);
  return true;
}

/**
 * Per le Create il nativeId non è noto finché browser.bookmarks.create() non risolve, ma
 * Chrome/Brave dispatchano l'evento onCreated PRIMA che quella Promise si risolva: un
 * suppress(created.id) chiamato dopo l'await arriva quindi troppo tardi. Si registra invece
 * un'attesa "per contenuto" (parent nativo + titolo + url) PRIMA di chiamare create(): quando
 * l'evento onCreated arriva (prima o dopo la risoluzione della Promise, in entrambi i casi),
 * viene fatto combaciare per contenuto e consumato, indipendentemente dall'ordine di arrivo.
 */
export interface PendingCreateKey {
  parentNativeId: string;
  title: string;
  url: string | null;
}

interface PendingCreateEntry {
  key: PendingCreateKey;
  timeout: ReturnType<typeof setTimeout>;
}

const pendingCreates: PendingCreateEntry[] = [];
const PENDING_CREATE_TIMEOUT_MS = 8000;

/**
 * Chrome/Brave normalizzano alcuni url (es. un dominio nudo "https://esempio.com" diventa
 * "https://esempio.com/") quando si crea un bookmark: l'evento onCreated riporta quindi un
 * url leggermente diverso da quello passato a create(). Si ignora una singola "/" finale
 * per non far fallire il matching a causa di questa normalizzazione.
 */
function normalizeUrlForMatch(url: string | null): string | null {
  if (url === null) {
    return null;
  }
  return url.endsWith("/") ? url.slice(0, -1) : url;
}

function keysMatch(a: PendingCreateKey, b: PendingCreateKey): boolean {
  return (
    a.parentNativeId === b.parentNativeId &&
    a.title === b.title &&
    normalizeUrlForMatch(a.url) === normalizeUrlForMatch(b.url)
  );
}

/** Da chiamare PRIMA di browser.bookmarks.create(...). */
export function registerPendingCreate(key: PendingCreateKey): void {
  const timeout = setTimeout(() => {
    const idx = pendingCreates.findIndex((entry) => entry.timeout === timeout);
    if (idx !== -1) {
      pendingCreates.splice(idx, 1);
      logger.warn("Timeout di attesa creazione scaduto: nessun evento onCreated corrispondente ricevuto in tempo");
    }
  }, PENDING_CREATE_TIMEOUT_MS);

  pendingCreates.push({ key, timeout });
}

/** Da chiamare nell'handler di onCreated: se combacia con un'attesa registrata, la consuma. */
export function tryConsumePendingCreate(key: PendingCreateKey): boolean {
  const idx = pendingCreates.findIndex((entry) => keysMatch(entry.key, key));
  if (idx === -1) {
    return false;
  }

  clearTimeout(pendingCreates[idx]!.timeout);
  pendingCreates.splice(idx, 1);
  return true;
}

/** Solo per i test: azzera lo stato tra un test e l'altro. */
export function _resetSuppressionSetForTests(): void {
  for (const timeout of suppressed.values()) {
    clearTimeout(timeout);
  }
  suppressed.clear();

  for (const entry of pendingCreates) {
    clearTimeout(entry.timeout);
  }
  pendingCreates.length = 0;
}
