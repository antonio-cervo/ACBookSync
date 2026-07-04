// Wrapper di log con la stessa disciplina del server: gli url dei bookmark non vanno mai
// loggati a livello "info", solo a livello "debug" (visibile solo se DEBUG_LOGGING è true).

const DEBUG_LOGGING = false;

export const logger = {
  info(message: string, ...args: unknown[]): void {
    console.log(`[ACBookSync] ${message}`, ...args);
  },
  warn(message: string, ...args: unknown[]): void {
    console.warn(`[ACBookSync] ${message}`, ...args);
  },
  error(message: string, ...args: unknown[]): void {
    console.error(`[ACBookSync] ${message}`, ...args);
  },
  /** Solo per dettagli sensibili (es. url dei bookmark): silenzioso a meno di DEBUG_LOGGING. */
  debug(message: string, ...args: unknown[]): void {
    if (DEBUG_LOGGING) {
      console.debug(`[ACBookSync:debug] ${message}`, ...args);
    }
  },
};
