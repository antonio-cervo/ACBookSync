// Fila unica per le scritture "leggi-modifica-riscrivi" su chrome.storage.local.
//
// Coda, mapping, lock di sync e retry queue sono ciascuno un unico oggetto in storage:
// chi li modifica legge l'oggetto intero, lo cambia in memoria e lo riscrive. Con degli
// await in mezzo, due operazioni sovrapposte (es. un evento dei preferiti mentre il ciclo
// di sync toglie dalla coda le modifiche confermate) partirebbero dallo stesso stato e la
// seconda scrittura cancellerebbe la prima, senza alcun errore. Qui tutte quelle
// operazioni passano da un'unica catena di promise e vengono eseguite una alla volta.
//
// Vale per un singolo contesto JS: è sufficiente perché coda, mapping, lock e retry queue
// sono scritti solo dal service worker (la pagina opzioni scrive solo la config).
//
// ATTENZIONE: non è rientrante. Una funzione eseguita dentro withStorageLock non deve
// chiamare un'altra funzione che usa withStorageLock (attenderebbe sé stessa per sempre):
// per questo il lock si prende solo nelle funzioni "foglia" degli store.

let tail: Promise<unknown> = Promise.resolve();

export function withStorageLock<T>(operation: () => Promise<T>): Promise<T> {
  const run = tail.then(operation, operation);
  tail = run.catch(() => undefined);
  return run;
}
