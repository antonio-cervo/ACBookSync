namespace ACBookSync.Core.Dtos;

/// <summary>Stato di conferma per ciascuna modifica ricevuta in un push.</summary>
public enum AckStatus
{
    Created,
    Updated,
    UpdatedAndRestored,
    Moved,
    MovedWithConflict,
    Deleted,
    AlreadyApplied,
    Rejected,
    /// <summary>Create con AdoptExistingExcept: esisteva già un nodo uguale, il client lo adotta (AssignedGuid) invece di crearne uno nuovo.</summary>
    Adopted
}

/// <summary>Esito dell'applicazione di una singola <see cref="NodeChangeDto"/> inviata dal client.</summary>
public class NodeAckDto
{
    public Guid? ClientChangeId { get; set; }

    public AckStatus Status { get; set; }

    /// <summary>Solo per Create: il Guid definitivo assegnato dal server al nuovo nodo.</summary>
    public Guid? AssignedGuid { get; set; }

    /// <summary>Solo per Create: eco del ClientProvisionalId per permettere il mapping lato client.</summary>
    public string? ClientProvisionalId { get; set; }

    /// <summary>Valorizzato solo se Status == Rejected.</summary>
    public string? RejectReason { get; set; }
}
