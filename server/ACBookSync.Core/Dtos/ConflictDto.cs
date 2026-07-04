using ACBookSync.Core.Enums;

namespace ACBookSync.Core.Dtos;

/// <summary>Rappresentazione di un conflitto loggato, per la lista GET /api/conflicts.</summary>
public class ConflictDto
{
    public long Id { get; set; }

    public Guid NodeGuid { get; set; }

    public Guid CompetingParentGuidA { get; set; }

    public Guid CompetingParentGuidB { get; set; }

    public Guid WinningParentGuid { get; set; }

    public ConflictType ConflictType { get; set; }

    public DateTimeOffset DetectedAt { get; set; }
}
