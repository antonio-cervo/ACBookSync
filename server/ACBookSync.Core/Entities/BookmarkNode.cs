using ACBookSync.Core.Enums;

namespace ACBookSync.Core.Entities;

/// <summary>
/// Nodo dell'albero dei preferiti (cartella o bookmark). Il Guid è generato dal server
/// ed è indipendente dagli id nativi dei singoli browser.
/// </summary>
public class BookmarkNode
{
    public Guid Guid { get; set; }

    /// <summary>Null solo per le 3 radici canoniche (toolbar/other/mobile).</summary>
    public Guid? ParentGuid { get; set; }

    public NodeType NodeType { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>Null per le cartelle.</summary>
    public string? Url { get; set; }

    /// <summary>Indice frazionario per l'ordinamento tra fratelli.</summary>
    public double Position { get; set; }

    public DateTimeOffset DateAdded { get; set; }

    /// <summary>Timestamp dell'ultima modifica, assegnato sempre dal server (mai dal client).</summary>
    public DateTimeOffset LastModified { get; set; }

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>Device che ha originato l'ultima modifica. Null per i nodi seed di sistema.</summary>
    public Guid? DeviceOriginId { get; set; }
}
