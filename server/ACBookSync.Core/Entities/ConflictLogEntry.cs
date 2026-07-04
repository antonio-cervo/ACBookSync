using ACBookSync.Core.Enums;

namespace ACBookSync.Core.Entities;

/// <summary>
/// Log di un conflitto risolto automaticamente durante l'applicazione delle modifiche
/// (es. move concorrente in due parent diversi). Consultabile in futuro dal client WinForms.
/// </summary>
public class ConflictLogEntry
{
    public long Id { get; set; }

    public Guid NodeGuid { get; set; }

    public Guid CompetingParentGuidA { get; set; }

    public Guid CompetingParentGuidB { get; set; }

    public Guid WinningParentGuid { get; set; }

    public ConflictType ConflictType { get; set; }

    public DateTimeOffset DetectedAt { get; set; }
}
