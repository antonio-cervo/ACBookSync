using ACBookSync.Core.Entities;

namespace ACBookSync.Core.Services;

/// <summary>Esito della valutazione di un conflitto di spostamento (move).</summary>
public record MoveConflictEvaluation(bool HasConflict, Guid CompetingParentGuidA, Guid CompetingParentGuidB, Guid WinningParentGuid);

/// <summary>
/// Regole di rilevamento/risoluzione conflitti, isolate da EF Core e da HTTP per essere
/// testabili unitariamente. Il "vincitore" è sempre l'operazione in corso di applicazione
/// (last-write-wins basato sull'ordine di arrivo sul server), qui si valuta solo se e come loggarlo.
/// </summary>
public interface IConflictResolver
{
    /// <summary>
    /// Rileva un conflitto di move: il client dichiara il parent che riteneva attuale
    /// (<paramref name="clientKnownParentGuid"/>); se diverso dal parent effettivo sul server
    /// (<paramref name="actualCurrentParentGuid"/>), un altro device ha spostato il nodo nel frattempo.
    /// </summary>
    MoveConflictEvaluation EvaluateMove(Guid actualCurrentParentGuid, Guid clientKnownParentGuid, Guid newParentGuid);

    /// <summary>Vero se il nodo su cui si sta applicando un Update è correntemente in stato tombstone.</summary>
    bool IsUpdateOnDeletedNode(BookmarkNode currentNode);

    /// <summary>Vero se il parent di destinazione è in stato tombstone e va ripristinato prima di procedere.</summary>
    bool ParentIsTombstoned(BookmarkNode? parentNode);
}
