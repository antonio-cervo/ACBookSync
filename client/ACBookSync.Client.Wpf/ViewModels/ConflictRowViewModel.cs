using ACBookSync.Client.Desktop.Resources;
using ACBookSync.Core.Dtos;

namespace ACBookSync.Client.Desktop.ViewModels;

/// <summary>Riga sola-lettura per la lista conflitti, già formattata per la UI.</summary>
public class ConflictRowViewModel(ConflictDto dto)
{
    public Guid NodeGuid { get; } = dto.NodeGuid;

    // Mappa esplicita invece di .ToString(): altrimenti in modalità italiana comparirebbe il nome
    // inglese dell'enum non tradotto. Manager.GetString ritorna la chiave stessa se manca una voce,
    // quindi un futuro valore di ConflictType non ancora tradotto resta comunque leggibile.
    public string ConflictType { get; } = Strings.Get($"ConflictType{dto.ConflictType}");

    public Guid CompetingParentGuidA { get; } = dto.CompetingParentGuidA;

    public Guid CompetingParentGuidB { get; } = dto.CompetingParentGuidB;

    public Guid WinningParentGuid { get; } = dto.WinningParentGuid;

    public string DetectedAt { get; } = dto.DetectedAt.LocalDateTime.ToString("g");
}
