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

    /// <summary>
    /// Solo per Delete in ingresso: i guid dei discendenti che il client sapeva essere dentro
    /// la cartella al momento della cancellazione. Se valorizzato, il server cancella solo
    /// questi e sposta nel parent della cartella i figli che il client non conosceva (aggiunti
    /// da un altro device, o arrivati lì per uno spostamento che il client non ha mai inviato),
    /// invece di cancellarli. Null = comportamento storico: si cancella tutto il contenuto.
    /// </summary>
    public List<Guid>? KnownDescendantGuids { get; set; }

    /// <summary>
    /// Solo per Create in ingresso: se valorizzato e sotto lo stesso parent esiste già un nodo
    /// vivo uguale (tipo, titolo e, per i preferiti, url) il cui guid non è in questo elenco,
    /// il server non crea nulla e risponde <see cref="AckStatus.Adopted"/> con quel guid.
    /// Serve a ricollegare un nodo locale che aveva perso il collegamento, senza doppioni.
    /// </summary>
    public List<Guid>? AdoptExistingExcept { get; set; }

    /// <summary>Valorizzato solo in uscita (pull): stato tombstone del nodo in questo snapshot.</summary>
    public bool? IsDeleted { get; set; }
}
