using ACBookSync.Core.Enums;

namespace ACBookSync.Core.Entities;

/// <summary>
/// Entry del changelog: ogni modifica ad un nodo genera una entry con sequenza
/// monotona crescente (Id), che funge da cursore per la sincronizzazione incrementale.
/// </summary>
public class ChangelogEntry
{
    /// <summary>Sequenza monotona crescente, usata come cursore di sincronizzazione.</summary>
    public long Id { get; set; }

    public Guid NodeGuid { get; set; }

    public ChangeOperation Operation { get; set; }

    public DateTimeOffset ServerTimestamp { get; set; }

    public Guid? DeviceOriginId { get; set; }

    /// <summary>Chiave di idempotenza dichiarata dal client per la singola modifica.</summary>
    public Guid? ClientChangeId { get; set; }

    /// <summary>Stato del nodo (JSON) subito dopo l'applicazione di questa operazione.</summary>
    public string PayloadSnapshot { get; set; } = string.Empty;
}
