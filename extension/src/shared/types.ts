// Specchio TypeScript dei DTO del server (server/ACBookSync.Core/Dtos/*.cs).
// Le stringhe degli enum devono combaciare ESATTAMENTE con i valori C# serializzati
// da JsonStringEnumConverter (es. "Create", non "create" né 0).

export type ChangeOperation = "Create" | "Update" | "Move" | "Delete";

export type NodeType = "Folder" | "Bookmark";

export type AckStatus =
  | "Created"
  | "Updated"
  | "UpdatedAndRestored"
  | "Moved"
  | "MovedWithConflict"
  | "Deleted"
  | "AlreadyApplied"
  | "Adopted"
  | "Rejected";

/** Specchio di NodeChangeDto.cs: i campi usati variano in base a `operation`. */
export interface NodeChangeDto {
  operation: ChangeOperation;
  clientChangeId: string | null;
  clientProvisionalId: string | null;
  nodeGuid: string | null;
  parentGuid: string | null;
  nodeType: NodeType | null;
  title: string | null;
  url: string | null;
  position: number | null;
  clientKnownParentGuid: string | null;
  /**
   * Solo per Delete di una cartella: i guid dei discendenti che il client sapeva essere
   * dentro al momento della cancellazione. Il server cancella solo quelli e mette in salvo
   * gli altri. null = comportamento storico (cancella tutto il contenuto).
   */
  knownDescendantGuids: string[] | null;
  /**
   * Solo per Create inviate dalla riconciliazione dei nodi non mappati: se sotto lo stesso
   * parent esiste già un nodo uguale (tipo, titolo, url) con un guid non in questo elenco,
   * il server lo "adotta" invece di crearne un doppione. null = Create normale.
   */
  adoptExistingExcept: string[] | null;
  /** Valorizzato solo in uscita (pull): stato tombstone del nodo in quello snapshot. */
  isDeleted: boolean | null;
}

/** Specchio di NodeAckDto.cs: esito dell'applicazione di una singola modifica inviata in push. */
export interface NodeAckDto {
  clientChangeId: string | null;
  status: AckStatus;
  assignedGuid: string | null;
  clientProvisionalId: string | null;
  rejectReason: string | null;
}

/** Specchio di SyncPullResponseDto.cs. */
export interface SyncPullResponseDto {
  newCursor: number;
  changes: NodeChangeDto[];
}

/** Specchio di SyncPushResponseDto.cs. */
export interface SyncPushResponseDto {
  newCursor: number;
  acks: NodeAckDto[];
}

/** Costruisce un NodeChangeDto vuoto con tutti i campi null, da riempire per singola operazione. */
export function emptyNodeChangeDto(operation: ChangeOperation): NodeChangeDto {
  return {
    operation,
    clientChangeId: null,
    clientProvisionalId: null,
    nodeGuid: null,
    parentGuid: null,
    nodeType: null,
    title: null,
    url: null,
    position: null,
    clientKnownParentGuid: null,
    knownDescendantGuids: null,
    adoptExistingExcept: null,
    isDeleted: null,
  };
}
