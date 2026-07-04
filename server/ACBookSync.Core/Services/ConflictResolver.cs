using ACBookSync.Core.Entities;

namespace ACBookSync.Core.Services;

public class ConflictResolver : IConflictResolver
{
    public MoveConflictEvaluation EvaluateMove(Guid actualCurrentParentGuid, Guid clientKnownParentGuid, Guid newParentGuid)
    {
        // Se il client conosceva correttamente il parent attuale, non c'è nessuna modifica concorrente da segnalare.
        if (actualCurrentParentGuid == clientKnownParentGuid)
        {
            return new MoveConflictEvaluation(false, actualCurrentParentGuid, newParentGuid, newParentGuid);
        }

        // Il parent attuale è diverso da quello atteso dal client: un altro device ha già spostato
        // il nodo. Vince comunque l'operazione in corso (è l'ultima applicata in ordine di arrivo server).
        return new MoveConflictEvaluation(true, actualCurrentParentGuid, newParentGuid, newParentGuid);
    }

    public bool IsUpdateOnDeletedNode(BookmarkNode currentNode) => currentNode.IsDeleted;

    public bool ParentIsTombstoned(BookmarkNode? parentNode) => parentNode is { IsDeleted: true };
}
