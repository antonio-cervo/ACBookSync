using ACBookSync.Core.Enums;

namespace ACBookSync.Core.Services;

/// <summary>
/// Stato del nodo subito dopo l'applicazione di una operazione: è quanto viene serializzato
/// in <see cref="Entities.ChangelogEntry.PayloadSnapshot"/> e riletto per rispondere alle pull.
/// </summary>
public record NodeSnapshotPayload(
    Guid? ParentGuid,
    NodeType NodeType,
    string Title,
    string? Url,
    double Position,
    bool IsDeleted);
