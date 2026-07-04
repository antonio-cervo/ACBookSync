namespace ACBookSync.Core.Enums;

/// <summary>
/// Tipo di conflitto rilevato e loggato durante l'applicazione delle modifiche.
/// </summary>
public enum ConflictType
{
    /// <summary>Due device hanno spostato lo stesso nodo in parent diversi senza conoscersi a vicenda.</summary>
    MoveConflict
}
