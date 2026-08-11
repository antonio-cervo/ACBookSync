using ACBookSync.Core.Dtos;

namespace ACBookSync.Client.Desktop.ViewModels;

/// <summary>Riga sola-lettura per la lista conflitti, già formattata per la UI.</summary>
public class ConflictRowViewModel(ConflictDto dto)
{
    public Guid NodeGuid { get; } = dto.NodeGuid;

    public string ConflictType { get; } = dto.ConflictType.ToString();

    public Guid CompetingParentGuidA { get; } = dto.CompetingParentGuidA;

    public Guid CompetingParentGuidB { get; } = dto.CompetingParentGuidB;

    public Guid WinningParentGuid { get; } = dto.WinningParentGuid;

    public string DetectedAt { get; } = dto.DetectedAt.LocalDateTime.ToString("g");
}
