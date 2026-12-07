// Chiavi di chrome.storage.local, tutte prefissate per non collidere con usi futuri
// (e per riuso diretto e identico nella Fase 3 Firefox, stesso schema di storage).

export const STORAGE_KEYS = {
  config: "acbooksync.config",
  mapping: "acbooksync.mapping",
  cursor: "acbooksync.cursor",
  pendingQueue: "acbooksync.pendingQueue",
  syncLock: "acbooksync.syncLock",
  firstSyncState: "acbooksync.firstSyncState",
  retryQueue: "acbooksync.retryQueue",
  rejectedCreates: "acbooksync.rejectedCreates",
} as const;
