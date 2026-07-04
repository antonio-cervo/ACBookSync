using ACBookSync.Core.Enums;

namespace ACBookSync.Core.Dtos;

/// <summary>
/// Rappresenta una singola modifica inviata dal client nel batch di push, oppure
/// una modifica restituita dal server nella risposta di pull (GetChangesSince).
/// I campi usati variano in base a <see cref="Operation"/>.
/// </summary>
public class NodeChangeDto
{
    public ChangeOperation Operation { get; set; }

    /// <summary>Chiave di idempotenza: obbligatoria in push, eco della stessa entry in pull.</summary>
    public Guid? ClientChangeId { get; set; }

    /// <summary>Solo per Create: id nativo locale del browser, per il mapping post-risposta.</summary>
    public string? ClientProvisionalId { get; set; }

    /// <summary>Guid del nodo: assente in Create in ingresso (verrà assegnato dal server), presente altrove.</summary>
    public Guid? NodeGuid { get; set; }

    /// <summary>Create: parent di destinazione. Move: nuovo parent.</summary>
    public Guid? ParentGuid { get; set; }

    public NodeType? NodeType { get; set; }

    public string? Title { get; set; }

    public string? Url { get; set; }

    /// <summary>Posizione richiesta dal client (facoltativa in Create: se assente, si esegue append).</summary>
    public double? Position { get; set; }

    /// <summary>
    /// Solo per Move in ingresso: il parent che il client riteneva attuale prima della propria modifica.
    /// Se diverso dal parent effettivo sul server, indica un conflitto reale con un'altra modifica concorrente.
    /// </summary>
    public Guid? ClientKnownParentGuid { get; set; }

    /// <summary>Valorizzato solo in uscita (pull): stato tombstone del nodo in questo snapshot.</summary>
    public bool? IsDeleted { get; set; }
}
